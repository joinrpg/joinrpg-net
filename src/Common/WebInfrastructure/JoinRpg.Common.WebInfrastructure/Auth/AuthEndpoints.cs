using System.Security.Claims;
using JoinRpg.Common.PrimitiveTypes;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;
using OpenIddict.Client.AspNetCore;

namespace JoinRpg.Common.WebInfrastructure.Auth;

/// <summary>
/// Общая часть логина через id.joinrpg.ru (OpenIddict): маппинг /login, /signin-joinrpg, /logout.
/// Приложение-специфичное сохранение пользователя и claims — в <see cref="IJoinUserLoginHandler"/>.
/// </summary>
public static class AuthEndpoints
{
    /// <summary>
    /// Регистрирует <c>/login</c>, <c>/signin-joinrpg</c> и <c>/logout</c>. При ошибке OIDC или
    /// нечитаемом claim <c>sub</c> callback отвечает 401 (Problem). После входа редиректит на
    /// <c>returnUrl</c> из запроса <c>/login</c>, а если его нет или он не локальный — на <c>/</c>.
    /// </summary>
    public static void MapAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/login", (string? returnUrl) =>
        {
            var properties = new AuthenticationProperties
            {
                // Едет внутри защищённого state и возвращается в result.Properties в callback.
                // Адрес callback'а сюда не относится, он задан в регистрации клиента.
                RedirectUri = GetLocalReturnUrl(returnUrl),
            };
            return Results.Challenge(properties, [OpenIddictClientAspNetCoreDefaults.AuthenticationScheme]);
        });

        endpoints.MapGet("/signin-joinrpg", async (
            HttpContext context,
            IJoinUserLoginHandler loginHandler,
            LoginPrincipalEnricher enricher,
            ILoggerFactory loggerFactory,
            CancellationToken cancellationToken) =>
        {
            var logger = loggerFactory.CreateLogger("Auth");

            var result = await context.AuthenticateAsync(OpenIddictClientAspNetCoreDefaults.AuthenticationScheme);
            if (!result.Succeeded)
            {
                logger.LogWarning("OIDC authentication failed: {Error}", result.Failure?.Message);
                return Results.Problem(
                    detail: result.Failure?.Message ?? "Authentication callback failed",
                    statusCode: StatusCodes.Status401Unauthorized);
            }

            var externalPrincipal = await enricher.EnrichAsync(result.Principal!, result.Properties, cancellationToken);

            var sub = externalPrincipal.FindFirstValue("sub");
            if (sub is null || !UserIdentification.TryParse(sub, provider: null, out var userId))
            {
                logger.LogWarning("Failed to extract user ID from claims. sub={Sub}, claims=[{Claims}]",
                    sub, string.Join(", ", externalPrincipal.Claims.Select(c => $"{c.Type}={c.Value}")));
                return Results.Problem(
                    detail: $"Could not extract numeric user ID from 'sub' claim (got: {sub})",
                    statusCode: StatusCodes.Status401Unauthorized);
            }

            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, userId.Value.ToString()),
            };

            await loginHandler.HandleLoginAsync(userId, externalPrincipal, claims, cancellationToken);

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            await context.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(identity));

            return Results.Redirect(result.Properties.RedirectUri ?? "/");
        });

        endpoints.MapGet("/logout", async (HttpContext context) =>
        {
            await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.Redirect("/");
        });
    }

    // Чужие адреса отбрасываем, иначе получится open redirect.
    // Не-ASCII кодируем (готовые %XX не меняются): на нём в заголовке Location Kestrel бросает исключение.
    private static string GetLocalReturnUrl(string? returnUrl)
        => RedirectHttpResult.IsLocalUrl(returnUrl)
            ? UriHelper.Encode(new Uri(returnUrl, UriKind.Relative))
            : "/";
}
