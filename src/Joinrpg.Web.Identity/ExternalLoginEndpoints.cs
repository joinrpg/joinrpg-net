using Joinrpg.Web.Identity;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Primitives;

namespace Microsoft.AspNetCore.Routing;

/// <summary>
/// Общий endpoint <c>POST /Account/PerformExternalLogin</c>: стартует вход через внешнего провайдера (Challenge).
/// Форму на него рисует компонент <c>ExternalLoginPicker</c>.
/// </summary>
public static class ExternalLoginEndpoints
{
    /// <summary>
    /// Маппит <c>POST /Account/PerformExternalLogin</c> с antiforgery-валидацией.
    /// </summary>
    /// <param name="externalLoginCallbackPath">Путь callback'а после возврата провайдера (куда редиректит Challenge).</param>
    /// <param name="callbackAction">Имя действия callback'а: уходит query-параметром <c>Action</c>, если задано.</param>
    public static IEndpointConventionBuilder MapJoinExternalLoginEndpoints(
        this IEndpointRouteBuilder endpoints,
        string externalLoginCallbackPath,
        string? callbackAction = null)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        var accountGroup = endpoints.MapGroup("/Account");

        accountGroup.MapPost("/PerformExternalLogin", (
            HttpContext context,
            [FromServices] JoinSignInManager signInManager,
            [FromForm] string provider,
            [FromForm] string returnUrl) =>
        {
            var query = new List<KeyValuePair<string, StringValues>>
            {
                new("ReturnUrl", returnUrl),
            };
            if (callbackAction is not null)
            {
                query.Add(new("Action", callbackAction));
            }

            var redirectUrl = UriHelper.BuildRelative(
                context.Request.PathBase,
                externalLoginCallbackPath,
                QueryString.Create(query));

            var properties = signInManager.ConfigureExternalAuthenticationProperties(provider, redirectUrl);
            return TypedResults.Challenge(properties, [provider]);
        }).WithMetadata(new RequireAntiforgeryTokenAttribute());

        return accountGroup;
    }
}
