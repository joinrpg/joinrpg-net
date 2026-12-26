using JoinRpg.Portal.Infrastructure.Authorization;
using JoinRpg.Web.AdminTools.SiteBanners;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace JoinRpg.Portal.Pages.Admin;

[AdminAuthorize]
public class SiteBannersModel(ISiteBannerClient client) : PageModel
{
    public IReadOnlyList<SiteBannerViewModel> Banners { get; private set; } = null!;

    // ToList: параметр острова сериализуется с runtime-типом, а тип коллекционного выражения [..] клиенту неизвестен
    public async Task OnGetAsync() => Banners = (await client.GetLatest()).ToList();
}
