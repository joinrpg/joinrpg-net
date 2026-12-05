using JoinRpg.Common.WebInfrastructure;
using Microsoft.Extensions.Options;

namespace JoinRpg.Web.Identity;

/// <summary>
/// Ссылка подтверждения email на IdPortal (<c>https://{IdHost}/Account/ConfirmEmail</c>).
/// Письма подтверждения шлёт только он: код из другого приложения IdPortal не примет.
/// </summary>
internal sealed class EmailConfirmationLinkBuilder(IOptions<JoinRpgHostNamesOptions> hostNames)
    : IEmailConfirmationLinkBuilder
{
    public string BuildConfirmEmailLink(UserIdentification userId, string code, string? returnUrl)
        => IdPortalLinks.BuildConfirmEmailLink(userId, code, returnUrl, hostNames.Value);
}
