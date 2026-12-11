using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace JoinRpg.Portal.Test.UriRouting;

/// <summary>
/// Портал с <see cref="RouteProbeMatcherPolicy"/>: спрашивает у настоящего роутинга, куда ведёт URL.
/// </summary>
public sealed class RouteProbeFixture : IDisposable
{
    private readonly IntegrationTestPortalFactory _baseFactory = new();
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public RouteProbeFixture()
    {
        _factory = _baseFactory.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            services => services.AddSingleton<MatcherPolicy, RouteProbeMatcherPolicy>()));
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });
    }

    public IServiceProvider ServerServices => _factory.Services;

    internal async Task<RouteProbeOutcome> ProbeAsync(Uri uri, HttpMethod method)
    {
        // Домен у серверных ссылок свой (BaseDomain из настроек) — роутингу важны только путь и query.
        var pathAndQuery = uri.IsAbsoluteUri ? uri.PathAndQuery : uri.OriginalString.Split('#')[0];
        using var request = new HttpRequestMessage(method, pathAndQuery);
        request.Headers.Add(RouteProbeMatcherPolicy.HeaderName, "1");
        using var response = await _client.SendAsync(request);

        var result = response.Headers.Contains(RouteProbeMatcherPolicy.HeaderName)
            ? await response.Content.ReadFromJsonAsync<RouteProbeResult>(RouteProbeResult.JsonOptions)
            : null;
        return new RouteProbeOutcome(method, pathAndQuery, (int)response.StatusCode, result);
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _baseFactory.Dispose();
    }
}

internal sealed record RouteProbeOutcome(HttpMethod Method, string PathAndQuery, int StatusCode, RouteProbeResult? Result)
{
    public override string ToString() => $"{Method} {PathAndQuery}";
}
