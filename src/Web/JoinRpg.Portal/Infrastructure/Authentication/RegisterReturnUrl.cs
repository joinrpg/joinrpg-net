using Microsoft.AspNetCore.Diagnostics;

namespace JoinRpg.Portal.Infrastructure.Authentication;

/// <summary>
/// Куда вернуть пользователя после регистрации по ссылке «Регистрация» из шапки.
/// </summary>
public static class RegisterReturnUrl
{
    /// <summary>
    /// Адрес текущей страницы. На страницах аккаунта (вход, сброс пароля) — <c>returnUrl</c> из их адреса: возвращаться
    /// на них самих незачем. На страницах ошибок — null: они перезапускают запрос, и его путь уже указывает на страницу ошибки.
    /// Безопасность адреса здесь не проверяется, это делает <see cref="Web.Identity.IdPortalLinks.BuildRegisterLinkFromMainHost"/>.
    /// </summary>
    public static string? Get(HttpContext context)
    {
        if (context.Features.Get<IStatusCodeReExecuteFeature>() is not null
            || context.Features.Get<IExceptionHandlerPathFeature>() is not null)
        {
            return null;
        }

        var request = context.Request;
        if (string.Equals(context.GetRouteValue("controller") as string, "Account", StringComparison.OrdinalIgnoreCase))
        {
            return request.Query["returnUrl"].FirstOrDefault();
        }

        return $"{request.PathBase}{request.Path}{request.QueryString}";
    }
}
