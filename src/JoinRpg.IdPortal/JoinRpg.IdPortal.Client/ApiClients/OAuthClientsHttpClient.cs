using JoinRpg.Common.WebComponents;
using JoinRpg.IdPortal.Client.OAuthAdmin;
using Microsoft.AspNetCore.Components.Forms;

namespace JoinRpg.IdPortal.Client.ApiClients;

internal class OAuthClientsHttpClient(HttpClient httpClient, AntiforgeryStateProvider antiforgery) : IOAuthClientsClient
{
    private const string BaseUri = "webapi/admin/oauth-clients";

    public async Task<IReadOnlyList<OAuthClientListItem>> GetClientsAsync()
        => await (await httpClient.GetAsync(BaseUri)).ReadFromJsonOrThrowProblem<List<OAuthClientListItem>>();

    public async Task<OAuthClientDetails> GetClientAsync(string clientId)
        => await (await httpClient.GetAsync($"{BaseUri}/details?clientId={Uri.EscapeDataString(clientId)}"))
            .ReadFromJsonOrThrowProblem<OAuthClientDetails>();

    public Task<string?> CreateAsync(OAuthClientModel client) => PostForSecretAsync("create", client);

    public Task<string?> UpdateAsync(OAuthClientModel client) => PostForSecretAsync("update", client);

    public async Task DeleteAsync(string clientId)
        => await (await PostAsync("delete", new OAuthClientRequest(clientId))).EnsureSuccessOrThrowProblem();

    public async Task<string> RegenerateSecretAsync(string clientId)
        => RequireSecret(await PostForSecretAsync("regenerate-secret", new OAuthClientRequest(clientId)));

    public async Task<string> CreateResourceServerAsync(OAuthResourceServerModel resourceServer)
        => RequireSecret(await PostForSecretAsync("create-resource-server", resourceServer));

    private async Task<string?> PostForSecretAsync<TBody>(string action, TBody body)
        => (await (await PostAsync(action, body)).ReadFromJsonOrThrowProblem<OAuthClientSecretResponse>()).Secret;

    private Task<HttpResponseMessage> PostAsync<TBody>(string action, TBody body)
        => httpClient.PostWithAntiforgeryAsync(antiforgery, $"{BaseUri}/{action}", body);

    private static string RequireSecret(string? secret)
        => secret ?? throw new InvalidOperationException("Сервер не вернул секрет клиента");
}
