using JoinRpg.Common.WebInfrastructure;
using Microsoft.AspNetCore.WebUtilities;

namespace JoinRpg.Web.Identity;

/// <summary>
/// Абсолютные ссылки на страницы IdPortal (<c>https://{IdHost}/...</c>) — для Portal и писем.
/// </summary>
public static class IdPortalLinks
{
    /// <summary>
    /// Ссылка на регистрацию в IdPortal со страниц Portal.
    /// returnUrl проверяется <see cref="ReturnUrlValidator.Validate"/>: локальный путь считается путём на
    /// <see cref="JoinRpgHostNamesOptions.MainHost"/> и становится абсолютным; небезопасный returnUrl не передаётся.
    /// </summary>
    public static string BuildRegisterLinkFromMainHost(string? returnUrl, JoinRpgHostNamesOptions hostNames)
        => BuildLinkFromMainHost("/Account/Register", returnUrl, hostNames);

    /// <summary>
    /// Ссылка на повторную отправку письма подтверждения email со страниц Portal.
    /// returnUrl обрабатывается так же, как в <see cref="BuildRegisterLinkFromMainHost"/>.
    /// </summary>
    public static string BuildResendEmailConfirmationLinkFromMainHost(string? returnUrl, JoinRpgHostNamesOptions hostNames)
        => BuildLinkFromMainHost("/Account/ResendEmailConfirmation", returnUrl, hostNames);

    private static string BuildLinkFromMainHost(string path, string? returnUrl, JoinRpgHostNamesOptions hostNames)
    {
        var url = $"https://{hostNames.IdHost}{path}";

        if (ReturnUrlValidator.Validate(returnUrl, hostNames) is not { } validated)
        {
            return url;
        }

        var absoluteReturnUrl = validated.StartsWith('/') ? $"https://{hostNames.MainHost}{validated}" : validated;
        return QueryHelpers.AddQueryString(url, "returnUrl", absoluteReturnUrl);
    }

    /// <summary>
    /// Ссылка на подтверждение email в IdPortal. Код должен быть выпущен самим IdPortal: чужой он не расшифрует
    /// (у Portal и IdPortal разные имена приложения Data Protection). Код передаётся как есть, параметры только экранируются для URL: письмо — plain text, HTML-кодирование не нужно.
    /// </summary>
    public static string BuildConfirmEmailLink(UserIdentification userId, string code, string? returnUrl, JoinRpgHostNamesOptions hostNames)
    {
        var query = new Dictionary<string, string?>
        {
            ["userId"] = userId.Value.ToString(),
            ["code"] = code,
        };
        if (returnUrl is not null)
        {
            query["returnUrl"] = returnUrl;
        }

        return QueryHelpers.AddQueryString($"https://{hostNames.IdHost}/Account/ConfirmEmail", query);
    }
}
