using JoinRpg.Web.Identity;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using OpenIddict.Server.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;
using static OpenIddict.Server.OpenIddictServerEvents;

namespace JoinRpg.IdPortal.OAuthServer;

/// <summary>
/// Выход с сайта через IdPortal: <c>connect/endsession</c> (OIDC RP-Initiated Logout) и его контракт со страницей,
/// на которой пользователь решает, выходить ли заодно из аккаунта (#6380).
/// </summary>
/// <remarks>
/// Ссылкой никого разлогинить нельзя: сессию завершает только POST формы этой страницы с antiforgery-токеном.
/// На сайт возвращает только OpenIddict, который к этому моменту уже сверил <c>client_id</c>, право на эндпоинт и
/// <c>post_logout_redirect_uri</c>. Отклонённый запрос до <see cref="EndSessionMethod"/> не доходит.
/// </remarks>
public static class EndSession
{
    public const string EndpointPath = "/connect/endsession";
    public const string PagePath = "/oauth/logout";

    /// <summary>Имя поля формы с решением пользователя и его значения.</summary>
    public const string DecisionField = "decision";
    public const string Logout = "logout";
    public const string Stay = "stay";

    /// <summary>
    /// Название сайта, на который вернётся пользователь, или <c>null</c>, если такой запрос <c>connect/endsession</c>
    /// отклонил бы. Страницу можно открыть и напрямую с любыми параметрами, поэтому верить им без проверки нельзя.
    /// </summary>
    public static async Task<string?> FindSiteNameAsync(
        IOpenIddictApplicationManager manager, string? clientId, string? postLogoutRedirectUri, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(clientId)
            || !Uri.TryCreate(postLogoutRedirectUri, UriKind.Absolute, out var uri)
            || await manager.FindByClientIdAsync(clientId, cancellationToken) is not { } application
            || !await manager.HasPermissionAsync(application, Permissions.Endpoints.EndSession, cancellationToken)
            || !await manager.ValidatePostLogoutRedirectUriAsync(application, postLogoutRedirectUri, cancellationToken))
        {
            return null;
        }

        // У адреса с собственной схемой (мобильное приложение) хоста может не быть.
        return uri.Host.Length > 0 ? uri.Host : await manager.GetDisplayNameAsync(application, cancellationToken) ?? clientId;
    }

    /// <summary>Параметры запроса, которые проходят через страницу выхода без изменений.</summary>
    public static IEnumerable<KeyValuePair<string, string?>> GetParameters(
        string? clientId, string? postLogoutRedirectUri, string? state)
        => new KeyValuePair<string, string?>[]
        {
            new(Parameters.ClientId, clientId),
            new(Parameters.PostLogoutRedirectUri, postLogoutRedirectUri),
            new(Parameters.State, state),
        }.Where(parameter => !string.IsNullOrEmpty(parameter.Value));

    internal static async Task<Results<RedirectHttpResult, SignOutHttpResult>> EndSessionMethod(
        HttpContext context,
        IAntiforgery antiforgery,
        SignInManager<JoinIdentityUser> signInManager)
    {
        var request = context.GetOpenIddictServerRequest()
            ?? throw new InvalidOperationException("The end session request cannot be retrieved.");
        var query = QueryString.Create(GetParameters(request.ClientId, request.PostLogoutRedirectUri, request.State));

        if (HttpMethods.IsPost(context.Request.Method))
        {
            // Явная проверка: обработчик не читает форму через [FromForm], и middleware сам токен не проверил бы.
            var decision = await antiforgery.IsRequestValidAsync(context)
                ? context.Request.Form[DecisionField].ToString()
                : null;

            switch (decision)
            {
                case Logout:
                    await signInManager.SignOutAsync();
                    return ReturnToSite(PagePath);
                case Stay:
                    return ReturnToSite("/");
                default:
                    // Токен устарел (вышли в соседней вкладке) или POST прислал сам сайт: спецификация это разрешает.
                    // Начинаем с GET, а не решаем здесь: на POST с чужого сайта cookie (SameSite=Lax) не приходит,
                    // и живая сессия выглядела бы завершённой.
                    return TypedResults.Redirect(EndpointPath + query);
            }
        }

        var isAuthenticated = (await context.AuthenticateAsync()).Principal is { Identity.IsAuthenticated: true };
        return isAuthenticated ? TypedResults.Redirect(PagePath + query) : ReturnToSite(PagePath);
    }

    /// <param name="localPath">Куда вести, если сайт не передал адрес возврата.</param>
    private static SignOutHttpResult ReturnToSite(string localPath)
        => TypedResults.SignOut(
            new AuthenticationProperties { RedirectUri = localPath },
            [OpenIddictServerAspNetCoreDefaults.AuthenticationScheme]);

    internal static void AddEndSession(this OpenIddictServerBuilder options)
    {
        options.SetEndSessionEndpointUris(EndpointPath.TrimStart('/'));

        options.AddEventHandler<ValidateEndSessionRequestContext>(configuration => configuration
            .UseSingletonHandler<RequireClientId>()
            .SetOrder(OpenIddictServerHandlers.Session.ValidateClientPostLogoutRedirectUri.Descriptor.Order - 500));
    }

    /// <summary>
    /// Без <c>client_id</c> OpenIddict принял бы адрес любого клиента. Требуем его, чтобы было известно, с какого сайта
    /// пришёл пользователь.
    /// </summary>
    internal sealed class RequireClientId : IOpenIddictServerHandler<ValidateEndSessionRequestContext>
    {
        public ValueTask HandleAsync(ValidateEndSessionRequestContext context)
        {
            if (!string.IsNullOrEmpty(context.PostLogoutRedirectUri) && string.IsNullOrEmpty(context.ClientId))
            {
                context.Reject(
                    error: Errors.InvalidRequest,
                    description: "The mandatory 'client_id' parameter is missing.");
            }

            return default;
        }
    }
}
