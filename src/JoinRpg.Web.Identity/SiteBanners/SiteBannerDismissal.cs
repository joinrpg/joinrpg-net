using System.Globalization;
using JoinRpg.Common.WebInfrastructure;
using JoinRpg.DomainTypes.SiteBanners;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace JoinRpg.Web.Identity.SiteBanners;

/// <summary>
/// Какие баннеры закрыты в этом браузере (ADR034). В cookie лежит наибольший закрытый id: показывается всегда
/// последний баннер аудитории, поэтому одного числа достаточно. У баннеров для мастеров cookie своя: id у аудиторий
/// общие, и закрытие нового мастерского баннера скрыло бы более старый общий.
/// </summary>
public class SiteBannerDismissal(IOptions<JoinRpgHostNamesOptions> hostNames)
{
    // Дольше браузеры cookie не хранят (RFC 6265bis, Chrome)
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(400);

    /// <summary>
    /// Имя включает основной хост: cookie прода с <c>Domain=joinrpg.ru</c> браузер шлёт и на dev.joinrpg.ru,
    /// а id баннеров у окружений свои. Двоеточие порта в имени cookie недопустимо.
    /// </summary>
    private string GetCookieName(bool mastersOnly)
        => (mastersOnly ? "JoinRpg.MastersSiteBanner." : "JoinRpg.SiteBanner.") + hostNames.Value.MainHost.Replace(':', '_');

    public bool IsDismissed(HttpRequest request, SiteBannerInfo banner)
        => banner.BannerId.Value <= GetDismissedId(request, banner.MastersOnly);

    public void Dismiss(HttpContext context, SiteBannerIdentification bannerId, bool mastersOnly)
    {
        // Не уменьшаем: закрытие старого баннера в давно открытой вкладке вернуло бы новый, уже закрытый
        var value = Math.Max(bannerId.Value, GetDismissedId(context.Request, mastersOnly));
        context.Response.Cookies.Append(GetCookieName(mastersOnly), value.ToString(CultureInfo.InvariantCulture), new CookieOptions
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

    private int GetDismissedId(HttpRequest request, bool mastersOnly)
        => int.TryParse(request.Cookies[GetCookieName(mastersOnly)], NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : 0;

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
