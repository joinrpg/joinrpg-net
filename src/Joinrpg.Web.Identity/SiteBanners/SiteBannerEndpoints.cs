using JoinRpg.DomainTypes.SiteBanners;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Joinrpg.Web.Identity.SiteBanners;

/// <summary>
/// Показ и закрытие баннера сайта (ADR034), общие для Portal и IdPortal.
/// </summary>
public static class SiteBannerEndpoints
{
    private const string DismissPath = "/site-banner/dismiss";

    public static IServiceCollection AddJoinSiteBanner(this IServiceCollection services)
        => services
            .AddMemoryCache()
            .AddSingleton<SiteBannerSource>()
            .AddSingleton<SiteBannerDismissal>();

    /// <summary>
    /// Крестик баннера. Antiforgery-токена нет намеренно, его заменяют проверки в <see cref="Dismiss"/>.
    /// </summary>
    public static IEndpointConventionBuilder MapJoinSiteBanner(this IEndpointRouteBuilder endpoints)
        => endpoints.MapPost(DismissPath, Dismiss);

    internal static string GetDismissAction(HttpRequest request, SiteBannerInfo banner)
        => $"{request.PathBase}{DismissPath}?bannerId={banner.BannerId.Value}{(banner.MastersOnly ? "&mastersOnly=true" : "")}";

    internal static async Task<RedirectHttpResult> Dismiss(
        int bannerId, HttpContext context, SiteBannerSource source, SiteBannerDismissal dismissal, bool mastersOnly = false)
    {
        // С чужого сайта cookie не приходит (SameSite=Lax), и ответ записал бы меньший id поверх большего,
        // то есть вернул бы закрытый баннер
        if (context.Request.Headers["Sec-Fetch-Site"] == "cross-site")
        {
            return TypedResults.LocalRedirect(GetReturnUrl(context.Request));
        }

        var last = (await source.GetLast()).GetLast(mastersOnly);
        if (last is null || last.BannerId.Value < bannerId)
        {
            // Другая реплика уже показывает новый баннер, а в нашем кеше ещё старый
            last = (await source.Reload()).GetLast(mastersOnly);
        }

        // Баннер, которого ещё нет, закрыть нельзя: иначе чужой сайт одним запросом скрыл бы и все будущие
        if (bannerId > 0 && bannerId <= last?.BannerId.Value)
        {
            dismissal.Dismiss(context, new SiteBannerIdentification(bannerId), mastersOnly);
        }

        return TypedResults.LocalRedirect(GetReturnUrl(context.Request));
    }

    /// <summary>
    /// Страница, с которой закрыли баннер. Нужна только без JS: скрипт отправляет запрос в фоне и никуда не переходит.
    /// </summary>
    private static string GetReturnUrl(HttpRequest request)
        => Uri.TryCreate(request.Headers.Referer, UriKind.Absolute, out var referer)
            && string.Equals(referer.Authority, request.Host.Value, StringComparison.OrdinalIgnoreCase)
            && RedirectHttpResult.IsLocalUrl(referer.PathAndQuery)
                ? referer.PathAndQuery
                : $"{request.PathBase}/";
}
