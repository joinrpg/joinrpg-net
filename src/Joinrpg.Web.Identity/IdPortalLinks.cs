using JoinRpg.Common.WebInfrastructure;
using Microsoft.AspNetCore.WebUtilities;

namespace Joinrpg.Web.Identity;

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
    {
        var registerUrl = $"https://{hostNames.IdHost}/Account/Register";

        if (ReturnUrlValidator.Validate(returnUrl, hostNames) is not { } validated)
        {
            return registerUrl;
        }

        var absoluteReturnUrl = validated.StartsWith('/') ? $"https://{hostNames.MainHost}{validated}" : validated;
        return QueryHelpers.AddQueryString(registerUrl, "returnUrl", absoluteReturnUrl);
    }

    /// <summary>
    /// Ссылка на подтверждение email в IdPortal. Код передаётся как есть (IdPortal принимает и Base64Url, и сырой токен),
    /// параметры только экранируются для URL: письмо — plain text, HTML-кодирование не нужно.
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
