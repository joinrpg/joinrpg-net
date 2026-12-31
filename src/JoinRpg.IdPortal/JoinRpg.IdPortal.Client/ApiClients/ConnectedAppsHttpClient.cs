using JoinRpg.Common.WebComponents;
using JoinRpg.IdPortal.Client.OAuth;
using Microsoft.AspNetCore.Components.Forms;

namespace JoinRpg.IdPortal.Client.ApiClients;

internal class ConnectedAppsHttpClient(HttpClient httpClient, AntiforgeryStateProvider antiforgery) : IConnectedAppsClient
{
    public async Task<IReadOnlyList<ConnectedAppViewModel>> GetAppsAsync()
        => await (await httpClient.GetAsync("webapi/connected-apps"))
            .ReadFromJsonOrThrowProblem<List<ConnectedAppViewModel>>();

    public async Task RevokeAsync(string applicationId)
    {
        var response = await httpClient.PostWithAntiforgeryAsync(
            antiforgery, "webapi/connected-apps/revoke", new RevokeConnectedAppRequest(applicationId));
        await response.EnsureSuccessOrThrowProblem();
    }
}
