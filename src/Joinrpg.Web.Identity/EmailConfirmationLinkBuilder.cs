using JoinRpg.Common.WebInfrastructure;
using Microsoft.Extensions.Options;

namespace Joinrpg.Web.Identity;

/// <summary>
/// Ссылка подтверждения email всегда ведёт на IdPortal (<c>https://{IdHost}/Account/ConfirmEmail</c>),
/// с какого бы хоста ни отправлялось письмо.
/// </summary>
internal sealed class EmailConfirmationLinkBuilder(IOptions<JoinRpgHostNamesOptions> hostNames)
    : IEmailConfirmationLinkBuilder
{
    public string BuildConfirmEmailLink(UserIdentification userId, string code, string? returnUrl)
        => IdPortalLinks.BuildConfirmEmailLink(userId, code, returnUrl, hostNames.Value);
}
