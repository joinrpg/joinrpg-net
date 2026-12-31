using JoinRpg.IdPortal.Client.OAuth;
using JoinRpg.IdPortal.Client.OAuthAdmin;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http.HttpResults;

namespace JoinRpg.IdPortal.WebApi;

/// <summary>API островов WebAssembly. Ходят в него по cookie со страниц самого IdPortal.</summary>
internal static class WebApiRegistration
{
    private const string Prefix = "/webapi";

    public static bool IsWebApiPath(PathString path) => path.StartsWithSegments(Prefix);

    public static IServiceCollection AddIdPortalWebApi(this IServiceCollection services)
    {
        // fetch молча идёт по редиректу и получает 200 со страницей входа — отказ выглядел бы успехом.
        _ = services.ConfigureApplicationCookie(options =>
        {
            options.Events.OnRedirectToLogin = context => RedirectUnlessWebApi(context, StatusCodes.Status401Unauthorized);
            options.Events.OnRedirectToAccessDenied = context => RedirectUnlessWebApi(context, StatusCodes.Status403Forbidden);
        });

        // Острова пререндерятся, поэтому их клиенты нужны и на сервере.
        return services
            .AddScoped<IConnectedAppsClient, ConnectedAppsViewService>()
            .AddScoped<IOAuthClientsClient, OAuthClientsViewService>();
    }

    public static void MapIdPortalWebApi(this IEndpointRouteBuilder endpoints)
    {
        var api = endpoints.MapGroup(Prefix)
            .RequireAuthorization()
            .AddEndpointFilter(ValidateAntiforgeryAsync);

        api.MapGet("connected-apps", async (IConnectedAppsClient client) => TypedResults.Ok(await client.GetAppsAsync()));
        api.MapPost("connected-apps/revoke", RevokeConnectedAppAsync);

        api.MapOAuthClients();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> RevokeConnectedAppAsync(
        RevokeConnectedAppRequest request, IConnectedAppsClient client)
    {
        if (string.IsNullOrWhiteSpace(request.ApplicationId))
        {
            return TypedResults.Problem(title: "Не указано приложение", statusCode: StatusCodes.Status400BadRequest);
        }
        await client.RevokeAsync(request.ApplicationId);
        return TypedResults.NoContent();
    }

    /// <summary>
    /// Проверяем сами: <c>UseAntiforgery()</c> отклоняет только эндпоинты, которые читают форму, а JSON пропускает.
    /// </summary>
    private static async ValueTask<object?> ValidateAntiforgeryAsync(
        EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var antiforgery = context.HttpContext.RequestServices.GetRequiredService<IAntiforgery>();

        // GET, HEAD, OPTIONS и TRACE IsRequestValidAsync пропускает.
        return await antiforgery.IsRequestValidAsync(context.HttpContext)
            ? await next(context)
            : TypedResults.Problem(
                title: "Страница устарела — обновите её и попробуйте ещё раз",
                statusCode: StatusCodes.Status400BadRequest);
    }

    private static Task RedirectUnlessWebApi(RedirectContext<CookieAuthenticationOptions> context, int apiStatusCode)
    {
        if (IsWebApiPath(context.Request.Path))
        {
            context.Response.StatusCode = apiStatusCode;
        }
        else
        {
            context.Response.Redirect(context.RedirectUri);
        }
        return Task.CompletedTask;
    }
}
