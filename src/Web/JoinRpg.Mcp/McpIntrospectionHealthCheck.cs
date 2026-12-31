using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;

namespace JoinRpg.Mcp;

/// <summary>
/// Пробная интроспекция: представляемся IdPortal настоящими Mcp:ClientId/Mcp:ClientSecret и
/// спрашиваем про заведомо недействительный токен. Если клиента нет или секрет не подходит,
/// /mcp отвечает 401 на любой токен, а по конфигу Portal этого не видно (#6691).
/// </summary>
/// <remarks>
/// Регистрируется как singleton: результат кэшируется, чтобы частые запросы /health не
/// нагружали IdPortal. Секрет уходит только в теле запроса — ни в описание, ни в логи не пишется.
///
/// Чего проверка не видит: что у клиента нет права на интроспекцию (завели обычного клиента, а не
/// resource server). OpenIddict отвергает мусорный токен раньше, чем смотрит на права, и отвечает
/// тем же <c>200 {"active": false}</c>.
/// </remarks>
internal sealed class McpIntrospectionHealthCheck(
    Uri issuer,
    McpResourceOptions mcpOptions,
    IHttpClientFactory httpClientFactory,
    TimeProvider timeProvider,
    ILogger<McpIntrospectionHealthCheck> logger) : IHealthCheck
{
    public const string HttpClientName = "McpIntrospectionHealthCheck";

    /// <summary>Меньше таймаута самого health check, чтобы успеть вернуть понятную причину.</summary>
    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(3);

    public static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(1);

    private const string ProbeToken = "mcp-health-check-invalid-token";

    private readonly Uri introspectionUri = new(issuer, "connect/introspect");
    private readonly SemaphoreSlim probeLock = new(1, 1);
    private CachedResult? cached;

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        await probeLock.WaitAsync(cancellationToken);
        try
        {
            if (cached is { } previous && timeProvider.GetUtcNow() < previous.ExpiresAt)
            {
                return previous.Result;
            }

            var result = await ProbeAsync(cancellationToken);
            cached = new CachedResult(result, timeProvider.GetUtcNow() + CacheDuration);
            return result;
        }
        finally
        {
            _ = probeLock.Release();
        }
    }

    private async Task<HealthCheckResult> ProbeAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var client = httpClientFactory.CreateClient(HttpClientName);
            using var content = new FormUrlEncodedContent(
            [
                new("client_id", mcpOptions.ClientId),
                new("client_secret", mcpOptions.ClientSecret),
                new("token", ProbeToken),
            ]);

            using var response = await client.PostAsync(introspectionUri, content, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            return Interpret(response.StatusCode, body);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException
            && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Пробная интроспекция MCP: IdPortal {IntrospectionUri} не ответил", introspectionUri);

            // Наш client_id — HTTPS-URL. Не найдя его у себя, IdPortal пробует скачать по нему
            // CIMD-документ и лишь потом отвечает invalid_client — это может не уложиться в таймаут.
            return ex is OperationCanceledException
                ? Unavailable("таймаут", $" Так может выглядеть и отсутствие клиента '{mcpOptions.ClientId}' в IdPortal.")
                : Unavailable("ошибка соединения");
        }
    }

    private HealthCheckResult Interpret(HttpStatusCode statusCode, string body)
    {
        var answer = ParseAnswer(body);

        if (statusCode == HttpStatusCode.OK && answer.HasActive)
        {
            return HealthCheckResult.Healthy("MCP включён, /mcp зарегистрирован, IdPortal принял Mcp:ClientId и Mcp:ClientSecret");
        }

        // Ошибка сервера — это не про нашу настройку, даже если тело похоже на ошибку OAuth.
        if ((int)statusCode >= 500 || answer.Error is null)
        {
            return Unavailable($"неожиданный ответ, HTTP {(int)statusCode}");
        }

        // error_uri у OpenIddict заканчивается кодом вида ID2052 — по нему видно, клиента нет
        // или не подошёл секрет.
        var error = answer.ErrorUri is null ? answer.Error : $"{answer.Error}, {answer.ErrorUri}";

        return HealthCheckResult.Degraded(answer.Error == "invalid_client"
            ? $"MCP включён, но IdPortal не принимает клиента '{mcpOptions.ClientId}' ({error}): клиент не найден "
                + "или секрет не подходит. /mcp отвечает 401 на любой токен. Если клиента нет, заведите resource server "
                + $"в IdPortal: {new Uri(issuer, "admin/oauthclients/create-resource-server")} , если есть — "
                + $"перегенерируйте его секрет: {new Uri(issuer, "admin/oauthclients")} . Затем пропишите клиента в "
                + "Mcp:ClientId/Mcp:ClientSecret."
            : $"MCP включён, но IdPortal отказал клиенту '{mcpOptions.ClientId}' в интроспекции ({error}). "
                + "/mcp отвечает 401 на любой токен.");
    }

    private HealthCheckResult Unavailable(string reason, string hint = "") => HealthCheckResult.Degraded(
        $"MCP включён, но IdPortal недоступен ({reason}): {introspectionUri}. Настройку клиента проверить не удалось.{hint}");

    private static IntrospectionAnswer ParseAnswer(string body)
    {
        try
        {
            using var json = JsonDocument.Parse(body);
            var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return default;
            }

            return new IntrospectionAnswer(
                HasActive: root.TryGetProperty("active", out var active)
                    && active.ValueKind is JsonValueKind.True or JsonValueKind.False,
                Error: GetString(root, "error"),
                ErrorUri: GetString(root, "error_uri"));
        }
        catch (JsonException)
        {
            return default;
        }
    }

    private static string? GetString(JsonElement root, string name)
        => root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private readonly record struct IntrospectionAnswer(bool HasActive, string? Error, string? ErrorUri);

    private sealed record CachedResult(HealthCheckResult Result, DateTimeOffset ExpiresAt);
}
