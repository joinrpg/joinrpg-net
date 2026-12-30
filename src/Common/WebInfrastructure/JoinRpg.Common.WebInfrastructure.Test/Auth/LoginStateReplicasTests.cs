using System.Net;
using System.Security.Claims;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.WebInfrastructure.Auth;
using JoinRpg.Common.WebInfrastructure.DataProtection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;
using Shouldly;
using Xunit;

namespace JoinRpg.Common.WebInfrastructure.Test.Auth;

/// <summary>
/// Вход, начатый на одной реплике, завершается на другой: <c>state</c> читает любая реплика
/// с теми же ключами Data Protection.
/// </summary>
public class LoginStateReplicasTests
{
    private const string Issuer = "https://id.example.com/";

    [Fact]
    public async Task State_IsReadByReplicaWithSameDataProtectionKeys()
    {
        var keys = new EphemeralDataProtectionProvider();
        await using var first = await StartReplica(keys);
        await using var second = await StartReplica(keys);

        var error = await FinishDeniedLogin(second, await StartLogin(first));

        // state прочитан: ошибку из ответа id.joinrpg.ru OpenIddict разбирает только после него
        error.ShouldContain(OpenIddictConstants.Errors.AccessDenied);
    }

    [Fact]
    public async Task State_IsRejectedByReplicaWithOtherDataProtectionKeys()
    {
        await using var first = await StartReplica(new EphemeralDataProtectionProvider());
        await using var second = await StartReplica(new EphemeralDataProtectionProvider());

        var error = await FinishDeniedLogin(second, await StartLogin(first));

        error.ShouldNotContain(OpenIddictConstants.Errors.AccessDenied);
        error.ShouldContain(OpenIddictConstants.Errors.InvalidToken);
    }

    private sealed record StartedLogin(string State, string Cookies);

    private static async Task<StartedLogin> StartLogin(WebApplication replica)
    {
        var response = await CreateClient(replica).GetAsync("/login");

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        var query = QueryHelpers.ParseQuery(response.Headers.Location.ShouldNotBeNull().Query);
        var cookies = response.Headers.GetValues("Set-Cookie").Select(cookie => cookie.Split(';')[0]);
        return new StartedLogin(query["state"].ToString(), string.Join("; ", cookies));
    }

    /// <summary>
    /// Возврат с отказом в доступе: OpenIddict сначала проверяет <c>state</c>, а запрос за токеном не нужен.
    /// </summary>
    private static async Task<string> FinishDeniedLogin(WebApplication replica, StartedLogin login)
    {
        var url = QueryHelpers.AddQueryString("/signin-joinrpg", new Dictionary<string, string?>
        {
            ["error"] = OpenIddictConstants.Errors.AccessDenied,
            ["state"] = login.State,
        });
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("Cookie", login.Cookies);

        var response = await CreateClient(replica).SendAsync(request);

        response.IsSuccessStatusCode.ShouldBeFalse();
        return await response.Content.ReadAsStringAsync();
    }

    private static HttpClient CreateClient(WebApplication replica)
    {
        var client = replica.GetTestClient();
        client.BaseAddress = new Uri("https://localhost/");
        return client;
    }

    private static async Task<WebApplication> StartReplica(IDataProtectionProvider keys)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["JoinRpgOidc:ClientId"] = "test-client",
            ["JoinRpgOidc:Issuer"] = Issuer,
        });

        builder.Services.AddJoinRpgAuthentication<DataProtectionDbContext>(builder.Configuration);
        builder.Services.AddSingleton(keys);
        builder.Services.AddScoped<IJoinUserLoginHandler, UnusedLoginHandler>();
        // Ключи OpenIddict у каждой реплики свои, как в разных контейнерах. Не убирать: сертификат разработки
        // на одной машине общий, и с ним тест проходил бы даже без Data Protection.
        builder.Services.AddOpenIddict().AddClient(client => client.Configure(options =>
        {
            options.EncryptionCredentials.Clear();
            options.SigningCredentials.Clear();
            // Без БД: защищённый state целиком в адресе, а не ссылкой на запись в хранилище токенов.
            options.DisableTokenStorage = true;
            options.Registrations.Single().Configuration = new OpenIddictConfiguration
            {
                Issuer = new Uri(Issuer),
                AuthorizationEndpoint = new Uri(Issuer + "connect/authorize"),
                TokenEndpoint = new Uri(Issuer + "connect/token"),
                GrantTypesSupported = { OpenIddictConstants.GrantTypes.AuthorizationCode },
                ResponseTypesSupported = { OpenIddictConstants.ResponseTypes.Code },
            };
        }).AddEphemeralEncryptionKey().AddEphemeralSigningKey());

        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapAuthEndpoints();
        await app.StartAsync();
        return app;
    }

    private sealed class UnusedLoginHandler : IJoinUserLoginHandler
    {
        public Task HandleLoginAsync(UserIdentification userId, ClaimsPrincipal externalPrincipal,
            List<Claim> claims, CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }
}
