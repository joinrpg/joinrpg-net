using JoinRpg.Common.WebInfrastructure;
using Microsoft.AspNetCore.Http.HttpResults;

namespace JoinRpg.Web.Identity;

/// <summary>
/// Проверка returnUrl, который приходит снаружи (из query) и потом попадает в ссылку письма
/// или в кнопку «Войти». Без неё получился бы open redirect на чужой сайт.
/// </summary>
public static class ReturnUrlValidator
{
    /// <summary>
    /// Возвращает returnUrl, если он безопасен, иначе null.
    /// Допустимы локальный путь (<c>/...</c>, но не <c>//...</c> и не <c>/\...</c>)
    /// и абсолютный http(s) URL на <see cref="JoinRpgHostNamesOptions.MainHost"/> или <see cref="JoinRpgHostNamesOptions.IdHost"/>.
    /// </summary>
    public static string? Validate(string? returnUrl, JoinRpgHostNamesOptions hostNames)
    {
        // Браузер выбрасывает из URL табы и переводы строк: «/\t/evil.example» превратился бы в «//evil.example»
        if (string.IsNullOrWhiteSpace(returnUrl) || returnUrl.Any(char.IsControl))
        {
            return null;
        }

        if (IsLocalPath(returnUrl))
        {
            return returnUrl;
        }

        return TryGetJoinRpgUri(returnUrl, hostNames) is not null ? returnUrl : null;
    }

    /// <summary>
    /// Возвращает returnUrl, если это локальный путь, иначе null — в том числе для абсолютного адреса на свой хост.
    /// </summary>
    public static string? GetLocalPath(string? returnUrl)
        => !string.IsNullOrWhiteSpace(returnUrl) && !returnUrl.Any(char.IsControl) && IsLocalPath(returnUrl) ? returnUrl : null;

    /// <summary>
    /// Если returnUrl — абсолютный http(s) URL на <see cref="JoinRpgHostNamesOptions.MainHost"/>, возвращает его путь с query.
    /// Иначе null.
    /// </summary>
    public static string? GetMainHostPathAndQuery(string? returnUrl, JoinRpgHostNamesOptions hostNames)
    {
        if (Validate(returnUrl, hostNames) is not { } validated || IsLocalPath(validated))
        {
            return null;
        }

        var uri = TryGetJoinRpgUri(validated, hostNames);
        // Путь проверяем ещё раз: у https://{MainHost}//evil.example он равен //evil.example, а это уже чужой сайт
        return uri is not null && IsSameAuthority(uri, hostNames.MainHost) && IsLocalPath(uri.PathAndQuery) ? uri.PathAndQuery : null;
    }

    /// <summary>
    /// returnUrl, который ведёт на сам IdPortal: локальный путь как есть,
    /// абсолютный URL на <see cref="JoinRpgHostNamesOptions.IdHost"/> — его путь с query. Иначе null:
    /// для адреса на <see cref="JoinRpgHostNamesOptions.MainHost"/> есть <see cref="BuildLoginLink"/>.
    /// </summary>
    public static string? GetIdPortalLocalReturnUrl(string? returnUrl, JoinRpgHostNamesOptions hostNames)
    {
        if (Validate(returnUrl, hostNames) is not { } validated)
        {
            return null;
        }

        if (IsLocalPath(validated))
        {
            return validated;
        }

        var uri = TryGetJoinRpgUri(validated, hostNames);
        // Путь проверяем ещё раз: у https://{IdHost}//evil.example он равен //evil.example, а это уже чужой сайт
        return uri is not null && IsSameAuthority(uri, hostNames.IdHost) && IsLocalPath(uri.PathAndQuery) ? uri.PathAndQuery : null;
    }

    /// <summary>
    /// Относительная ссылка на страницу IdPortal с сохранением returnUrl. Небезопасный returnUrl не передаётся.
    /// Для входа со страниц из писем нужен <see cref="BuildLoginLink"/>.
    /// </summary>
    public static string AddReturnUrl(string page, string? returnUrl, JoinRpgHostNamesOptions hostNames)
        => Validate(returnUrl, hostNames) is { } validated
            ? $"{page}?returnUrl={Uri.EscapeDataString(validated)}"
            : page;

    /// <summary>
    /// Ссылка «Войти» со страниц IdPortal с сохранением returnUrl.
    /// returnUrl на <see cref="JoinRpgHostNamesOptions.MainHost"/> — вход Portal (<c>https://{MainHost}/Account/Login</c>),
    /// чтобы пользователь вернулся туда, откуда начал; локальный или на IdHost — вход IdPortal; иначе вход IdPortal без returnUrl.
    /// </summary>
    public static string BuildLoginLink(string? returnUrl, JoinRpgHostNamesOptions hostNames)
    {
        if (GetMainHostPathAndQuery(returnUrl, hostNames) is { } mainHostPath)
        {
            return $"https://{hostNames.MainHost}/Account/Login?returnUrl={Uri.EscapeDataString(mainHostPath)}";
        }

        return GetIdPortalLocalReturnUrl(returnUrl, hostNames) is { } localReturnUrl
            ? $"Account/Login?returnUrl={Uri.EscapeDataString(localReturnUrl)}"
            : "Account/Login";
    }

    // Та же проверка, что у Url.IsLocalUrl в MVC: отсекает //host, /\host и управляющие символы.
    // «~/...» она пропускает, но тильду понимает только MVC: редирект Blazor в IdPortal увёл бы на /~/... и 404
    private static bool IsLocalPath(string url) => url[0] == '/' && RedirectHttpResult.IsLocalUrl(url);

    private static Uri? TryGetJoinRpgUri(string url, JoinRpgHostNamesOptions hostNames)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
            || !string.IsNullOrEmpty(uri.UserInfo))
        {
            return null;
        }

        return IsSameAuthority(uri, hostNames.MainHost) || IsSameAuthority(uri, hostNames.IdHost) ? uri : null;
    }

    // Хосты в настройках записаны как host[:port] — сравниваем с Authority (порт по умолчанию в ней опущен).
    private static bool IsSameAuthority(Uri uri, string host)
        => string.Equals(uri.Authority, host, StringComparison.OrdinalIgnoreCase);
}
