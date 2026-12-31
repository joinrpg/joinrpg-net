using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OAuth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace JoinRpg.Web.Identity;

/// <summary>
/// Отмена и сбой входа на стороне соцсети. Без этих обработчиков отмена кончается 404, а сбой — исключением,
/// и returnUrl теряется.
/// </summary>
/// <remarks>
/// Возвращаем туда же, куда и после успеха, но без внешней cookie: страница callback'а увидит, что входа не было,
/// и сама отправит на форму входа (или в профиль, если соцсеть привязывали).
/// </remarks>
public static class ExternalLoginRemoteFailure
{
    /// <summary>
    /// Признак сбоя в query: форма входа по нему показывает сообщение. Это флаг, а не текст, иначе чужая ссылка
    /// могла бы показать на нашей странице что угодно.
    /// </summary>
    public const string FailedParameter = "externalLoginFailed";

    // Отдельного типа у этой ошибки в ASP.NET нет, только текст. Если он изменится, она станет Error, а не потеряется
    private const string CorrelationFailedMessage = "Correlation failed.";

    public static string AddFailedFlag(string url) => QueryHelpers.AddQueryString(url, FailedParameter, "true");

    internal static void Configure(OAuthOptions options)
    {
        options.Events.OnAccessDenied = context =>
        {
            GetLogger(context.HttpContext).LogInformation("Пользователь отменил вход через {loginProvider}", context.Scheme.Name);
            return RedirectAsync(context, context.Properties?.RedirectUri ?? "/Account/Login");
        };

        options.Events.OnRemoteFailure = context =>
        {
            // Протухшая correlation-cookie — вернулись слишком поздно или в другом браузере, чинить тут нечего
            var level = context.Failure?.Message == CorrelationFailedMessage ? LogLevel.Information : LogLevel.Error;
            GetLogger(context.HttpContext).Log(level, context.Failure, "Не удался вход через {loginProvider}", context.Scheme.Name);

            // При исключении в обмене с соцсетью Properties пусты, но state всё ещё в запросе.
            // Он зашифрован, поэтому RedirectUri в нём — наш. Битый state Unprotect превращает в null.
            var properties = context.Properties ?? options.StateDataFormat.Unprotect(context.Request.Query["state"]);
            return RedirectAsync(context, AddFailedFlag(properties?.RedirectUri ?? "/Account/Login"));
        };
    }

    private static async Task RedirectAsync(HandleRequestContext<RemoteAuthenticationOptions> context, string url)
    {
        await context.HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
        context.Response.Redirect(url);
        context.HandleResponse();
    }

    private static ILogger GetLogger(HttpContext httpContext)
        => httpContext.RequestServices.GetRequiredService<ILogger<ExternalLoginFlowService>>();
}
