using JoinRpg.DomainTypes.SiteBanners;
using JoinRpg.Web.AdminTools.SiteBanners;

namespace JoinRpg.Blazor.Client.ApiClients;

public class SiteBannerHttpClient(HttpClient httpClient, CsrfTokenProvider csrfTokenProvider) : ISiteBannerClient
{
    public async Task<IReadOnlyList<SiteBannerViewModel>> GetLatest()
        => await (await httpClient.GetAsync("webapi/SiteBanner/GetLatest"))
            .ReadFromJsonOrThrowProblem<List<SiteBannerViewModel>>();

    public Task Publish(SiteBannerPublishRequest request) => Post("webapi/SiteBanner/Publish", request);

    public Task ChangeText(SiteBannerIdentification bannerId, SiteBannerTextRequest request)
        => Post($"webapi/SiteBanner/ChangeText?bannerId={bannerId.Value}", request);

    public Task Withdraw(SiteBannerIdentification bannerId)
        => Post<SiteBannerTextRequest>($"webapi/SiteBanner/Withdraw?bannerId={bannerId.Value}", request: null);

    // Дженерик, а не базовый тип: JsonContent.Create сериализует по объявленному типу и потерял бы MastersOnly
    private async Task Post<TRequest>(string uri, TRequest? request)
        where TRequest : SiteBannerTextRequest
    {
        await csrfTokenProvider.SetCsrfToken(httpClient);
        var response = await httpClient.PostAsync(uri, request is null ? null : JsonContent.Create(request));
        await response.EnsureSuccessOrThrowProblem();
    }
}
