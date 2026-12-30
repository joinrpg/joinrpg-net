using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.WebInfrastructure.Auth;
using JoinRpg.Common.WebInfrastructure.DataProtection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using OpenIddict.Abstractions;
using OpenIddict.Client;
using Shouldly;
using Xunit;

namespace JoinRpg.Common.WebInfrastructure.Test.Auth;

/// <summary>
/// Полный круг входа (/login → id-сервер → /signin-joinrpg) с настоящим клиентом OpenIddict:
/// returnUrl должен пережить поездку внутри state.
/// </summary>
public class AuthEndpointsReturnUrlTests
{
    private const string ClientId = "test-client";

    [Fact]
    public async Task ReturnsToClosedPageAfterLogin()
    {
        await using var idServer = await FakeIdServer.Start();
        await using var app = await StartApp(idServer);
        using var client = CreateClient(app);

        var closedPage = await client.GetAsync("/closed?tab=1&name=%D0%B8%D0%B3%D1%80%D0%B0");
        var loginUrl = closedPage.Headers.Location.ShouldNotBeNull();
        loginUrl.AbsolutePath.ShouldBe("/login");

        (await Login(client, idServer, loginUrl.PathAndQuery))
            .ShouldBe("/closed?tab=1&name=%D0%B8%D0%B3%D1%80%D0%B0");
    }

    /// <summary>
    /// Kestrel, в отличие от TestServer, бросает исключение на не-ASCII в Location.
    /// </summary>
    [Fact]
    public async Task EncodesNonAsciiReturnUrlOnce()
    {
        await using var idServer = await FakeIdServer.Start();
        await using var app = await StartApp(idServer);
        using var client = CreateClient(app);

        (await Login(client, idServer, "/login?returnUrl=" + Uri.EscapeDataString("/игры/42?name=%D0%B8&tab=1#top")))
            .ShouldBe("/%D0%B8%D0%B3%D1%80%D1%8B/42?name=%D0%B8&tab=1#top");
    }

    [Theory]
    [InlineData("/login")]
    [InlineData("/login?returnUrl=")]
    [InlineData("/login?returnUrl=https%3A%2F%2Fevil.example%2F")]
    [InlineData("/login?returnUrl=%2F%2Fevil.example")]
    [InlineData("/login?returnUrl=%2F%5Cevil.example")]
    public async Task GoesToRootWithoutLocalReturnUrl(string loginUrl)
    {
        await using var idServer = await FakeIdServer.Start();
        await using var app = await StartApp(idServer);
        using var client = CreateClient(app);

        (await Login(client, idServer, loginUrl)).ShouldBe("/");
    }

    private static async Task<string> Login(HttpClient client, FakeIdServer idServer, string loginUrl)
    {
        var challenge = await client.GetAsync(loginUrl);
        challenge.StatusCode.ShouldBe(HttpStatusCode.Redirect);

        var query = QueryHelpers.ParseQuery(challenge.Headers.Location.ShouldNotBeNull().Query);
        idServer.Nonce = query["nonce"].ToString();

        using var callbackRequest = new HttpRequestMessage(
            HttpMethod.Get,
            QueryHelpers.AddQueryString("/signin-joinrpg", new Dictionary<string, string?>
            {
                ["code"] = "test-code",
                ["state"] = query["state"].ToString(),
            }));
        // TestServer сам cookie не хранит, а OpenIddict сверяет state с correlation cookie
        callbackRequest.Headers.Add("Cookie", challenge.Headers.GetValues("Set-Cookie").Select(cookie => cookie.Split(';')[0]));

        var callback = await client.SendAsync(callbackRequest);
        callback.StatusCode.ShouldBe(HttpStatusCode.Redirect, await callback.Content.ReadAsStringAsync());
        return callback.Headers.Location.ShouldNotBeNull().OriginalString;
    }

    private static HttpClient CreateClient(WebApplication app)
    {
        var client = app.GetTestClient();
        client.BaseAddress = new Uri("https://localhost/");
        return client;
    }

    private static async Task<WebApplication> StartApp(FakeIdServer idServer)
    {
        var builder = WebApplication.CreateBuilder();
        _ = builder.WebHost.UseTestServer();
        builder.Configuration["JoinRpgOidc:Issuer"] = idServer.Issuer.AbsoluteUri;
        builder.Configuration["JoinRpgOidc:ClientId"] = ClientId;
        builder.Configuration["JoinRpgOidc:ClientSecret"] = "test-secret";

        builder.Services.AddJoinRpgAuthentication<DataProtectionDbContext>(builder.Configuration);
        _ = builder.Services.AddSingleton<IJoinUserLoginHandler, NoOpLoginHandler>();
        _ = builder.Services.Configure<OpenIddictClientOptions>(options =>
        {
            options.DisableTokenStorage = true; // без БД
            options.Registrations.Single().Configuration = idServer.Configuration;
        });

        var app = builder.Build();
        _ = app.UseAuthentication();
        _ = app.UseAuthorization();
        app.MapAuthEndpoints();
        _ = app.MapGet("/closed", () => "closed").RequireAuthorization();
        await app.StartAsync();
        return app;
    }

    private sealed class NoOpLoginHandler : IJoinUserLoginHandler
    {
        public Task HandleLoginAsync(UserIdentification userId, ClaimsPrincipal externalPrincipal, List<Claim> claims, CancellationToken cancellationToken)
            => Task.CompletedTask;
    }

    private sealed class FakeIdServer : IAsyncDisposable
    {
        private readonly SigningCredentials signingCredentials =
            new(new RsaSecurityKey(RSA.Create(2048)) { KeyId = "test-key" }, SecurityAlgorithms.RsaSha256);
        private readonly WebApplication app;

        private FakeIdServer()
        {
            var builder = WebApplication.CreateBuilder();
            _ = builder.WebHost.UseUrls("http://127.0.0.1:0");
            app = builder.Build();
            _ = app.MapPost("/connect/token", () => Results.Json(new Dictionary<string, object>
            {
                ["access_token"] = "test-access-token",
                ["token_type"] = "Bearer",
                ["expires_in"] = 3600,
                ["id_token"] = CreateIdToken(),
            }));
            _ = app.MapGet("/connect/user_info", () => Results.Json(new { sub = "42" }));
        }

        public string? Nonce { get; set; }

        public Uri Issuer => new(app.Urls.Single() + "/");

        public OpenIddictConfiguration Configuration
        {
            get
            {
                var configuration = new OpenIddictConfiguration
                {
                    Issuer = Issuer,
                    AuthorizationEndpoint = new Uri(Issuer, "connect/authorize"),
                    TokenEndpoint = new Uri(Issuer, "connect/token"),
                };
                _ = configuration.GrantTypesSupported.Add(OpenIddictConstants.GrantTypes.AuthorizationCode);
                _ = configuration.ResponseTypesSupported.Add(OpenIddictConstants.ResponseTypes.Code);
                _ = configuration.ResponseModesSupported.Add(OpenIddictConstants.ResponseModes.Query);
                _ = configuration.TokenEndpointAuthMethodsSupported.Add(OpenIddictConstants.ClientAuthenticationMethods.ClientSecretPost);
                configuration.SigningKeys.Add(signingCredentials.Key);
                return configuration;
            }
        }

        public static async Task<FakeIdServer> Start()
        {
            var server = new FakeIdServer();
            await server.app.StartAsync();
            return server;
        }

        public ValueTask DisposeAsync() => app.DisposeAsync();

        private string CreateIdToken() => new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Issuer.AbsoluteUri,
            Audience = ClientId,
            IssuedAt = DateTime.UtcNow,
            Expires = DateTime.UtcNow.AddMinutes(5),
            Claims = new Dictionary<string, object> { ["sub"] = "42", ["nonce"] = Nonce ?? "" },
            SigningCredentials = signingCredentials,
        });
    }
}
