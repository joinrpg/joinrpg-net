using JoinRpg.Common.WebComponents;
using JoinRpg.Data.Interfaces;
using JoinRpg.DomainTypes.SiteBanners;
using JoinRpg.Markdown;
using JoinRpg.Services.Interfaces;
using JoinRpg.Web.AdminTools.SiteBanners;

namespace JoinRpg.WebPortal.Managers.AdminTools;

internal class SiteBannerViewService(ISiteBannerRepository repository, ISiteBannerService service) : ISiteBannerClient
{
    // Старые баннеры никому не нужны: менять можно только последний
    private const int ShownCount = 5;

    public async Task<IReadOnlyList<SiteBannerViewModel>> GetLatest()
        => [.. (await repository.GetLatest(ShownCount)).Select((banner, index) => new SiteBannerViewModel(
            banner.BannerId,
            banner.Text.Value,
            banner.Text.ToHtmlString().Value,
            banner.CreatedAt,
            new UserLinkViewModel(banner.CreatedBy),
            banner.WithdrawnAt,
            IsCurrent: index == 0 && banner.WithdrawnAt is null))]; // новые сверху

    public Task Publish(SiteBannerTextRequest request) => service.Publish(request.Text);

    public Task ChangeText(SiteBannerIdentification bannerId, SiteBannerTextRequest request)
        => service.ChangeText(bannerId, request.Text);

    public Task Withdraw(SiteBannerIdentification bannerId) => service.Withdraw(bannerId);
}
