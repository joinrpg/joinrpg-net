using JoinRpg.DomainTypes.SiteBanners;
using JoinRpg.Web.AdminTools.SiteBanners;

namespace JoinRpg.Blazor.Client.ApiClients;

public class SiteBannerHttpClient(HttpClient httpClient, CsrfTokenProvider csrfTokenProvider) : ISiteBannerClient
{
    public async Task<IReadOnlyList<SiteBannerViewModel>> GetLatest()
        => await (await httpClient.GetAsync("webapi/SiteBanner/GetLatest"))
            .ReadFromJsonOrThrowProblem<List<SiteBannerViewModel>>();

    public Task Publish(SiteBannerTextRequest request) => Post("webapi/SiteBanner/Publish", request);

    public Task ChangeText(SiteBannerIdentification bannerId, SiteBannerTextRequest request)
        => Post($"webapi/SiteBanner/ChangeText?bannerId={bannerId.Value}", request);

    public Task Withdraw(SiteBannerIdentification bannerId)
        => Post($"webapi/SiteBanner/Withdraw?bannerId={bannerId.Value}", request: null);

    private async Task Post(string uri, SiteBannerTextRequest? request)
    {
        await csrfTokenProvider.SetCsrfToken(httpClient);
        var response = await httpClient.PostAsync(uri, request is null ? null : JsonContent.Create(request));
        await response.EnsureSuccessOrThrowProblem();
    }
}
