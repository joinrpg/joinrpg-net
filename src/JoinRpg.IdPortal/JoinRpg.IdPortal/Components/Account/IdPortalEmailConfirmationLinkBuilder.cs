using JoinRpg.Common.WebInfrastructure;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace JoinRpg.IdPortal.Components.Account;

/// <summary>
/// Ссылка подтверждения email на IdPortal: <c>https://{IdHost}/Account/ConfirmEmail</c>.
/// Письмо — plain text, поэтому ссылка не HTML-кодируется, параметры только экранируются для URL.
/// </summary>
internal sealed class IdPortalEmailConfirmationLinkBuilder(IOptions<JoinRpgHostNamesOptions> hostNames)
    : IEmailConfirmationLinkBuilder
{
    public string BuildConfirmEmailLink(UserIdentification userId, string code, string? returnUrl)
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

        return QueryHelpers.AddQueryString($"https://{hostNames.Value.IdHost}/Account/ConfirmEmail", query);
    }
}
