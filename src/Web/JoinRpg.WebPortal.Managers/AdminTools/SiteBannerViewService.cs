using JoinRpg.Common.WebComponents;
using JoinRpg.Data.Interfaces;
using JoinRpg.DomainTypes.SiteBanners;
using JoinRpg.Markdown;
using JoinRpg.Services.Interfaces;
using JoinRpg.Web.AdminTools.SiteBanners;

namespace JoinRpg.WebPortal.Managers.AdminTools;

internal class SiteBannerViewService(ISiteBannerRepository repository, ISiteBannerService service) : ISiteBannerClient
{
    // Старые баннеры никому не нужны: менять можно только последний у каждой аудитории
    private const int ShownCountPerAudience = 5;

    public async Task<IReadOnlyList<SiteBannerViewModel>> GetLatest()
    {
        var banners = await repository.GetLatest(ShownCountPerAudience);
        var lastIds = banners.GroupBy(b => b.MastersOnly).Select(g => g.Max(b => b.BannerId.Value)).ToHashSet();
        return [.. banners.Select(banner => new SiteBannerViewModel(
            banner.BannerId,
            banner.Text.Value,
            banner.Text.ToHtmlString().Value,
            banner.MastersOnly,
            banner.CreatedAt,
            new UserLinkViewModel(banner.CreatedBy),
            banner.WithdrawnAt,
            IsCurrent: banner.WithdrawnAt is null && lastIds.Contains(banner.BannerId.Value)))];
    }

    public Task Publish(SiteBannerPublishRequest request) => service.Publish(request.Text, request.MastersOnly);

    public Task ChangeText(SiteBannerIdentification bannerId, SiteBannerTextRequest request)
        => service.ChangeText(bannerId, request.Text);

    public Task Withdraw(SiteBannerIdentification bannerId) => service.Withdraw(bannerId);
}
