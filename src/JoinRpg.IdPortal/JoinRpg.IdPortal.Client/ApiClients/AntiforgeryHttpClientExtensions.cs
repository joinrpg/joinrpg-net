using Microsoft.AspNetCore.Components.Forms;

namespace JoinRpg.IdPortal.Client.ApiClients;

internal static class AntiforgeryHttpClientExtensions
{
    /// <summary>Имя заголовка по умолчанию у <c>AntiforgeryOptions.HeaderName</c>.</summary>
    private const string HeaderName = "RequestVerificationToken";

    /// <summary>
    /// POST с antiforgery-токеном: без него /webapi отвечает 400. Токен страницы Blazor передаёт в WASM сам.
    /// </summary>
    public static async Task<HttpResponseMessage> PostWithAntiforgeryAsync<TBody>(
        this HttpClient httpClient, AntiforgeryStateProvider antiforgery, string uri, TBody body)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, uri) { Content = JsonContent.Create(body) };
        if (antiforgery.GetAntiforgeryToken() is { } token)
        {
            request.Headers.Add(HeaderName, token.Value);
        }
        return await httpClient.SendAsync(request);
    }
}
