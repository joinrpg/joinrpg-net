using System.Globalization;
using JoinRpg.Common.WebInfrastructure;
using JoinRpg.DomainTypes.SiteBanners;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace Joinrpg.Web.Identity.SiteBanners;

/// <summary>
/// Какие баннеры закрыты в этом браузере (ADR034). В cookie лежит наибольший закрытый id: показывается всегда
/// последний баннер, поэтому одного числа достаточно.
/// </summary>
public class SiteBannerDismissal(IOptions<JoinRpgHostNamesOptions> hostNames)
{
    // Дольше браузеры cookie не хранят (RFC 6265bis, Chrome)
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(400);

    /// <summary>
    /// Имя включает основной хост: cookie прода с <c>Domain=joinrpg.ru</c> браузер шлёт и на dev.joinrpg.ru,
    /// а id баннеров у окружений свои. Двоеточие порта в имени cookie недопустимо.
    /// </summary>
    public string CookieName => "JoinRpg.SiteBanner." + hostNames.Value.MainHost.Replace(':', '_');

    public bool IsDismissed(HttpRequest request, SiteBannerIdentification bannerId)
        => bannerId.Value <= GetDismissedId(request);

    public void Dismiss(HttpContext context, SiteBannerIdentification bannerId)
    {
        // Не уменьшаем: закрытие старого баннера в давно открытой вкладке вернуло бы новый, уже закрытый
        var value = Math.Max(bannerId.Value, GetDismissedId(context.Request));
        context.Response.Cookies.Append(CookieName, value.ToString(CultureInfo.InvariantCulture), new CookieOptions
        {
            Domain = GetSharedDomain(context.Request.Host.Host),
            Path = "/",
            MaxAge = Lifetime,
            HttpOnly = true,
            Secure = context.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            IsEssential = true,
        });
    }

    private int GetDismissedId(HttpRequest request)
        => int.TryParse(request.Cookies[CookieName], NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : 0;

    /// <summary>
    /// Общий домен порталов, если хост IdPortal — поддомен основного (прод). Иначе <c>null</c> — cookie своя у каждого хоста:
    /// на чужой домен браузер её не примет.
    /// </summary>
    private string? GetSharedDomain(string requestHost)
    {
        var mainHost = new HostString(hostNames.Value.MainHost).Host;
        var idHost = new HostString(hostNames.Value.IdHost).Host;
        return IsSubdomain(idHost, mainHost) && (IsSame(requestHost, mainHost) || IsSubdomain(requestHost, mainHost))
            ? mainHost
            : null;
    }

    private static bool IsSame(string host, string other) => string.Equals(host, other, StringComparison.OrdinalIgnoreCase);

    private static bool IsSubdomain(string host, string parent) => host.EndsWith("." + parent, StringComparison.OrdinalIgnoreCase);
}
