using System.Net;
using System.Text;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JoinRpg.IdPortal.OAuthServer.Cimd;

public interface ICimdMetadataLoader
{
    Task<CimdDocument?> LoadAsync(CimdClientId clientId, CancellationToken ct = default);
}

/// <summary>
/// Скачивает и валидирует Client ID Metadata Document. Все ограничения — из §6
/// <see href="https://drafts.oauth.net/draft-ietf-oauth-client-id-metadata-document/draft-ietf-oauth-client-id-metadata-document.html">CIMD</see>:
/// только https, никаких приватных адресов, без редиректов, с таймаутом и лимитом размера.
/// </summary>
/// <remarks>
/// Если напрямую документ недоступен, а прокси настроен (<see cref="CimdProxyOptions"/>), запрос
/// повторяется через него. Так обходится региональная блокировка: claude.ai отдаёт нашему
/// кластеру 302 на /app-unavailable-in-region.
/// </remarks>
public sealed class CimdMetadataLoader(
    IHttpClientFactory httpClientFactory,
    IOptions<CimdProxyOptions> proxyOptions,
    IMemoryCache cache,
    ILogger<CimdMetadataLoader> logger) : ICimdMetadataLoader
{
    internal const string DirectClientName = "JoinRpg.Cimd.Direct";
    internal const string ProxyClientName = "JoinRpg.Cimd.Proxy";

    private const string DirectRoute = "напрямую";
    private const string ProxyRoute = "через прокси";

    /// <summary>§6.6: рекомендованный максимум — 5 КБ.</summary>
    internal const int MaxDocumentBytes = 5 * 1024;

    internal static readonly TimeSpan MinCacheLifetime = TimeSpan.FromMinutes(5);
    internal static readonly TimeSpan MaxCacheLifetime = TimeSpan.FromHours(24);

    /// <summary>Бюджет единственного запроса, когда прокси не настроен.</summary>
    internal TimeSpan SingleAttemptTimeout { get; init; } = RequestTimeout;

    /// <summary>Сколько ждать прямого запроса, когда есть запасной путь.</summary>
    internal TimeSpan DirectAttemptTimeout { get; init; } = DirectWithFallbackTimeout;

    /// <summary>Бюджет на обе попытки вместе.</summary>
    internal TimeSpan TotalTimeout { get; init; } = TotalWithFallbackTimeout;

    public async Task<CimdDocument?> LoadAsync(CimdClientId clientId, CancellationToken ct = default)
    {
        var cacheKey = $"cimd:{clientId.Url}";
        if (cache.TryGetValue<CimdDocument>(cacheKey, out var cached))
        {
            return cached;
        }

        var (document, cacheFor) = await FetchAsync(clientId, ct);
        if (document is null)
        {
            // §4.4: ошибки и невалидные документы не кэшируем, иначе временный сбой у клиента
            // заморозил бы отказ на часы.
            return null;
        }

        cache.Set(cacheKey, document, cacheFor);
        return document;
    }

    private async Task<(CimdDocument? Document, TimeSpan CacheFor)> FetchAsync(
        CimdClientId clientId, CancellationToken ct)
    {
        // Проверка — до любых запросов: прокси не должен становиться её обходом.
        if (!await CimdAddressGuard.IsHostAllowedAsync(clientId.Url.Host, ct))
        {
            logger.LogWarning(
                "CIMD: отказ, хост {Host} не резолвится или резолвится в приватный либо loopback адрес",
                clientId.Host);
            return (null, default);
        }

        var proxyUri = GetProxyUri();
        if (proxyUri is null)
        {
            var single = await AttemptAsync(DirectClientName, DirectRoute, clientId, SingleAttemptTimeout, ct, ct);
            return (single.Document, single.CacheFor);
        }

        using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
        budget.CancelAfter(TotalTimeout);

        var direct = await AttemptAsync(
            DirectClientName, DirectRoute, clientId, DirectAttemptTimeout, budget.Token, ct);
        if (!direct.IsUnreachable)
        {
            return (direct.Document, direct.CacheFor);
        }

        logger.LogInformation("CIMD: повторяем запрос {Url} через прокси {Proxy}", clientId.Url, proxyUri);

        var viaProxy = await AttemptAsync(
            ProxyClientName, ProxyRoute, clientId, TotalTimeout, budget.Token, ct);
        if (viaProxy.Document is not null)
        {
            logger.LogInformation("CIMD: документ {Url} получен через прокси {Proxy}", clientId.Url, proxyUri);
        }
        else if (viaProxy.IsUnreachable)
        {
            logger.LogWarning(
                "CIMD: документ {Url} не удалось скачать ни напрямую, ни через прокси {Proxy}",
                clientId.Url, proxyUri);
        }

        return (viaProxy.Document, viaProxy.CacheFor);
    }

    private Uri? GetProxyUri()
    {
        var options = proxyOptions.Value;
        if (!options.IsConfigured)
        {
            return null;
        }

        if (options.TryGetUri(out var uri))
        {
            return uri;
        }

        // Сам адрес не пишем: в нём могут оказаться учётные данные.
        logger.LogError("CIMD: адрес прокси в настройках некорректен, работаем без прокси");
        return null;
    }

    /// <summary>
    /// Итог одной попытки. <paramref name="IsUnreachable"/> — ответа 2xx не получили, другой путь
    /// может помочь. Если документ пришёл, но не прошёл проверку, другой путь его не исправит.
    /// </summary>
    private readonly record struct Attempt(CimdDocument? Document, TimeSpan CacheFor, bool IsUnreachable)
    {
        public static Attempt Unreachable => new(null, default, IsUnreachable: true);
        public static Attempt Rejected => new(null, default, IsUnreachable: false);
    }

    private async Task<Attempt> AttemptAsync(
        string clientName, string route, CimdClientId clientId, TimeSpan timeout,
        CancellationToken budgetToken, CancellationToken callerToken)
    {
        // Свой таймер, а не HttpClient.Timeout: тот при ResponseHeadersRead не действует на
        // чтение тела, и сервер, замолчавший после заголовков, держал бы запрос бесконечно.
        using var attemptCts = CancellationTokenSource.CreateLinkedTokenSource(budgetToken);
        attemptCts.CancelAfter(timeout);

        try
        {
            using var httpClient = httpClientFactory.CreateClient(clientName);
            using var request = new HttpRequestMessage(HttpMethod.Get, clientId.Url);
            request.Headers.Accept.ParseAdd("application/json");
            using var response = await httpClient.SendAsync(
                request, HttpCompletionOption.ResponseHeadersRead, attemptCts.Token);

            return await ReadResponseAsync(response, route, clientId, attemptCts.Token);
        }
        catch (OperationCanceledException) when (callerToken.IsCancellationRequested)
        {
            // Клиент ушёл — ответа никто не ждёт, повторять незачем.
            return Attempt.Rejected;
        }
        catch (Exception e) when (e is HttpRequestException or IOException or OperationCanceledException)
        {
            logger.LogWarning(e, "CIMD: не удалось скачать документ по {Url} {Route}", clientId.Url, route);
            return Attempt.Unreachable;
        }
    }

    private async Task<Attempt> ReadResponseAsync(
        HttpResponseMessage response, string route, CimdClientId clientId, CancellationToken ct)
    {
        // Редиректы выключены на уровне handler'а: 3xx приезжает сюда как обычный ответ.
        // Следовать за ними нельзя — это обход проверки адреса.
        if (!response.IsSuccessStatusCode)
        {
            // Для редиректа обязательно пишем, куда он ведёт: без этого причина неотличима
            // от любого другого отказа. На dev по этому логу выяснилось, что claude.ai
            // отдаёт кластеру 302 на /app-unavailable-in-region, то есть блокирует регион, —
            // а по одному «ответил 302» это выглядело как наша поломка и стоило часа поисков.
            if (response.StatusCode is >= HttpStatusCode.MovedPermanently and < HttpStatusCode.BadRequest)
            {
                logger.LogWarning(
                    "CIMD: {Url} {Route} ответил {Status} с редиректом на {Location}. За редиректами мы "
                    + "не ходим намеренно (это обход проверки адреса). Возможная причина — домен "
                    + "клиента блокирует регион, из которого идёт запрос.",
                    clientId.Url, route, (int)response.StatusCode,
                    response.Headers.Location?.ToString() ?? "(заголовок Location отсутствует)");
            }
            else
            {
                logger.LogWarning(
                    "CIMD: {Url} {Route} ответил {Status}", clientId.Url, route, (int)response.StatusCode);
            }

            return Attempt.Unreachable;
        }

        if (!IsJson(response.Content.Headers.ContentType?.MediaType))
        {
            logger.LogWarning("CIMD: {Url} {Route} вернул content-type {Type}, ожидался JSON",
                clientId.Url, route, response.Content.Headers.ContentType?.MediaType);
            return Attempt.Rejected;
        }

        var json = await ReadLimitedAsync(response, ct);
        if (json is null)
        {
            logger.LogWarning("CIMD: документ по {Url} ({Route}) превышает {Limit} байт",
                clientId.Url, route, MaxDocumentBytes);
            return Attempt.Rejected;
        }

        var result = CimdDocument.Validate(json, clientId);
        if (!result.IsValid)
        {
            logger.LogWarning("CIMD: документ по {Url} ({Route}) невалиден — {Error}",
                clientId.Url, route, result.Error);
            return Attempt.Rejected;
        }

        return new Attempt(result.Document, ResolveCacheLifetime(response), IsUnreachable: false);
    }

    private static bool IsJson(string? mediaType) =>
        mediaType is not null
        && (mediaType.Equals("application/json", StringComparison.OrdinalIgnoreCase)
            || (mediaType.StartsWith("application/", StringComparison.OrdinalIgnoreCase)
                && mediaType.EndsWith("+json", StringComparison.OrdinalIgnoreCase)));

    /// <summary>
    /// Читает не больше <see cref="MaxDocumentBytes"/>, не доверяя Content-Length: сервер мог
    /// его не прислать или соврать. Больше лимита — отказ, а не усечение (усечённый JSON
    /// всё равно не распарсится, но отказ честнее).
    /// </summary>
    private static async Task<string?> ReadLimitedAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.Content.Headers.ContentLength > MaxDocumentBytes)
        {
            return null;
        }

        using var stream = await response.Content.ReadAsStreamAsync(ct);
        var buffer = new byte[MaxDocumentBytes + 1];
        var total = 0;

        while (total < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(total), ct);
            if (read == 0)
            {
                break;
            }
            total += read;
        }

        return total > MaxDocumentBytes ? null : Encoding.UTF8.GetString(buffer, 0, total);
    }

    /// <summary>
    /// §4.4: уважаем HTTP-заголовки кэширования, но со своими границами — чтобы клиент не мог
    /// ни заставить нас ходить к нему на каждый запрос, ни залипнуть на устаревшем документе.
    /// </summary>
    private static TimeSpan ResolveCacheLifetime(HttpResponseMessage response)
    {
        var cacheControl = response.Headers.CacheControl;
        if (cacheControl is { NoStore: true } or { NoCache: true })
        {
            return MinCacheLifetime;
        }

        if (cacheControl?.MaxAge is { } maxAge)
        {
            return Clamp(maxAge);
        }

        if (response.Content.Headers.Expires is { } expires)
        {
            return Clamp(expires - DateTimeOffset.UtcNow);
        }

        return MinCacheLifetime;
    }

    private static TimeSpan Clamp(TimeSpan value) =>
        value < MinCacheLifetime ? MinCacheLifetime
        : value > MaxCacheLifetime ? MaxCacheLifetime
        : value;

    /// <summary>
    /// Общий бюджет на запрос. Держим заведомо больше времени установки соединения
    /// (<see cref="ConnectTimeout"/>), иначе таймаут срабатывал бы до того, как соединение
    /// вообще установится.
    /// </summary>
    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(15);

    /// <summary>
    /// Прямой запрос при настроенном прокси: ждём меньше, чтобы осталось время на вторую
    /// попытку, но с запасом на медленное рукопожатие (см. <see cref="ConnectTimeout"/>).
    /// </summary>
    internal static readonly TimeSpan DirectWithFallbackTimeout = TimeSpan.FromSeconds(10);

    /// <summary>Обе попытки вместе: столько пользователь ждёт ответа /connect/authorize.</summary>
    internal static readonly TimeSpan TotalWithFallbackTimeout = TimeSpan.FromSeconds(20);

    /// <summary>
    /// Время на установку соединения. В .NET это включает и TLS-рукопожатие, а не только TCP,
    /// и у CDN оно бывает неожиданно долгим: у документа Claude Code измерено ~0,08 с на TCP
    /// и ~4,6 с на TLS. Прежние 3 с не дожидались рукопожатия, документ не скачивался, и
    /// клиент получал invalid_client — без намёка на настоящую причину.
    /// </summary>
    public static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Чем сервер представляется, когда идёт за документом клиента. Владелец домена должен
    /// видеть в своих логах, кто его дёргает, а пустой User-Agent вдобавок режут многие WAF.
    /// </summary>
    private const string UserAgent = "JoinRpg-IdPortal-CIMD/1.0 (+https://joinrpg.ru)";

    /// <summary>Таймаут выключен: время каждой попытки ограничивает сам загрузчик.</summary>
    public static void ConfigureHttpClient(HttpClient client)
    {
        client.Timeout = Timeout.InfiniteTimeSpan;
        client.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
    }

    /// <summary>Handler без редиректов; с <paramref name="proxy"/> — ходит через этот прокси.</summary>
    public static HttpMessageHandler CreateHandler(CimdProxyOptions? proxy = null)
    {
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.All,
            ConnectTimeout = ConnectTimeout,
        };

        if (proxy is not null)
        {
            if (!proxy.TryGetUri(out var proxyUri))
            {
                // Молча пойти напрямую нельзя: в логах это выглядело бы как запрос через прокси.
                handler.Dispose();
                throw new InvalidOperationException("Адрес прокси для CIMD некорректен");
            }

            var webProxy = new WebProxy(proxyUri);
            if (!string.IsNullOrEmpty(proxy.Username))
            {
                webProxy.Credentials = new NetworkCredential(proxy.Username, proxy.Password);
            }

            handler.Proxy = webProxy;
            handler.UseProxy = true;
        }

        return handler;
    }
}
