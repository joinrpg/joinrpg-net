using Joinrpg.Web.Identity;

namespace JoinRpg.Portal.Infrastructure.Authentication;

/// <summary>
/// Ссылка подтверждения email на Portal: <c>/Account/ConfirmEmail</c> на хосте текущего запроса.
/// </summary>
internal class PortalEmailConfirmationLinkBuilder(LinkGenerator linkGenerator, IHttpContextAccessor httpContextAccessor)
    : IEmailConfirmationLinkBuilder
{
    public string BuildConfirmEmailLink(UserIdentification userId, string code, string? returnUrl)
    {
        var httpContext = httpContextAccessor.HttpContext
            ?? throw new InvalidOperationException("Ссылку подтверждения email можно построить только внутри запроса");

        var values = new RouteValueDictionary { ["userId"] = userId.Value, ["code"] = code };
        if (returnUrl is not null)
        {
            values["returnUrl"] = returnUrl;
        }

        return linkGenerator.GetUriByAction(httpContext, "ConfirmEmail", "Account", values)
            ?? throw new InvalidOperationException();
    }
}
