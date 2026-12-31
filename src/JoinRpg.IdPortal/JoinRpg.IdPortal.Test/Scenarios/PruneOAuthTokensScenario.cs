using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using JoinRpg.IdPortal.OAuthServer;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace JoinRpg.IdPortal.Test.Scenarios;

/// <summary>
/// Очистка токенов OpenIddict (#6380) на настоящей PostgreSQL. База общая на коллекцию, поэтому тесты смотрят
/// только на свои записи; чужие свежие, и джоба их не трогает.
/// </summary>
[Collection("IdPortal")]
public class PruneOAuthTokensScenario(IdPortalApplicationFactory factory)
{
    private const string RedirectUri = "http://localhost/prune-callback";
    private const string McpResource = $"https://{IdPortalApplicationFactory.MainHost}/mcp";

    private static readonly TimeSpan Old = PruneOAuthTokensJob.MinimumAge + TimeSpan.FromDays(1);
    private static readonly TimeSpan Fresh = PruneOAuthTokensJob.MinimumAge - TimeSpan.FromDays(1);
    private static readonly TimeSpan Expired = TimeSpan.FromHours(-1);
    private static readonly TimeSpan NotExpired = TimeSpan.FromDays(30);

    [Fact]
    public async Task Tokens_OnlyOldAndFinishedAreRemoved()
    {
        var oldExpired = await CreateTokenAsync(Statuses.Valid, Old, Expired);
        var oldRedeemed = await CreateTokenAsync(Statuses.Redeemed, Old, NotExpired);
        var oldRevoked = await CreateTokenAsync(Statuses.Revoked, Old, NotExpired);
        var oldValid = await CreateTokenAsync(Statuses.Valid, Old, NotExpired);
        var freshExpired = await CreateTokenAsync(Statuses.Valid, Fresh, Expired);
        var freshRedeemed = await CreateTokenAsync(Statuses.Redeemed, Fresh, NotExpired);

        await RunJobAsync();

        (await TokenExistsAsync(oldExpired)).ShouldBeFalse();
        (await TokenExistsAsync(oldRedeemed)).ShouldBeFalse();
        (await TokenExistsAsync(oldRevoked)).ShouldBeFalse();
        (await TokenExistsAsync(oldValid)).ShouldBeTrue();
        (await TokenExistsAsync(freshExpired)).ShouldBeTrue();
        (await TokenExistsAsync(freshRedeemed)).ShouldBeTrue();
    }

    /// <summary>Токены уходят раньше авторизаций, поэтому хватает одного запуска.</summary>
    [Fact]
    public async Task Authorizations_RevokedAndEmptyAdHocAreRemovedInOneRun()
    {
        var revokedConsent = await CreateAuthorizationAsync(AuthorizationTypes.Permanent, Statuses.Revoked, Old);
        var revokedWithToken = await CreateAuthorizationAsync(AuthorizationTypes.AdHoc, Statuses.Revoked, Old);
        // Токен сам по себе действующий: удалить его можно только из-за отозванной авторизации.
        var tokenOfRevoked = await CreateTokenAsync(Statuses.Valid, Old, NotExpired, revokedWithToken);
        var finishedSignIn = await CreateAuthorizationAsync(AuthorizationTypes.AdHoc, Statuses.Valid, Old);
        _ = await CreateTokenAsync(Statuses.Redeemed, Old, Expired, finishedSignIn);
        var freshRevoked = await CreateAuthorizationAsync(AuthorizationTypes.AdHoc, Statuses.Revoked, Fresh);

        await RunJobAsync();

        (await AuthorizationExistsAsync(revokedConsent)).ShouldBeFalse();
        (await TokenExistsAsync(tokenOfRevoked)).ShouldBeFalse();
        (await AuthorizationExistsAsync(revokedWithToken)).ShouldBeFalse();
        (await AuthorizationExistsAsync(finishedSignIn)).ShouldBeFalse();
        (await AuthorizationExistsAsync(freshRevoked)).ShouldBeTrue();
    }

    [Fact]
    public async Task Consent_ValidWithoutTokens_IsKeptForever()
    {
        var consent = await CreateAuthorizationAsync(AuthorizationTypes.Permanent, Statuses.Valid, TimeSpan.FromDays(1000));

        await RunJobAsync();
        await RunJobAsync();

        (await AuthorizationExistsAsync(consent)).ShouldBeTrue();
    }

    /// <summary>
    /// MCP-клиент подключился 160 дней назад, последний раз обновил токен 80 дней назад: refresh-токену (90 дней)
    /// осталось жить десять. После очистки он обязан обновиться, а согласие — не спрашиваться заново.
    /// </summary>
    [Fact]
    public async Task McpClient_IdleFor80Days_StillRefreshesAndKeepsConsent()
    {
        var clientId = PublishDocument();
        var client = await LoginAsync();
        var firstToken = await ConnectAsync(client, clientId);
        await AgeAsync(clientId, TimeSpan.FromDays(80));
        var currentToken = await RefreshAsync(client, clientId, firstToken);
        await AgeAsync(clientId, TimeSpan.FromDays(80));

        await RunJobAsync();

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IdPortalDbContext>();
            // От подключения ничего не осталось, последняя пара токенов на месте.
            (await TokensOf(db, clientId).Select(t => t.Type).ToListAsync())
                .ShouldBe([TokenTypeIdentifiers.AccessToken, TokenTypeIdentifiers.RefreshToken], ignoreOrder: true);
            (await AuthorizationsOf(db, clientId).Select(a => a.Type).ToListAsync())
                .ShouldBe([AuthorizationTypes.Permanent, AuthorizationTypes.AdHoc], ignoreOrder: true);
        }

        _ = await RefreshAsync(client, clientId, currentToken);

        var authorize = await client.GetAsync(BuildAuthorizeUrl(clientId, CreateVerifier()));
        authorize.StatusCode.ShouldBe(HttpStatusCode.Found);
        authorize.Headers.Location!.ToString().ShouldStartWith(RedirectUri);
    }

    /// <summary>
    /// Токен украли, и вор обновил его первым. Законный клиент вернулся через 80 дней со своим, уже погашенным:
    /// очистка не должна была его удалить, иначе сервер не распознает кражу и доступ вора переживёт повтор.
    /// </summary>
    [Fact]
    public async Task RedeemedRefreshToken_ReplayedAfter80Days_StillRevokesChain()
    {
        var clientId = PublishDocument();
        var client = await LoginAsync();
        var stolenToken = await ConnectAsync(client, clientId);
        var thiefToken = await RefreshAsync(client, clientId, stolenToken);
        await AgeAsync(clientId, TimeSpan.FromDays(80));

        await RunJobAsync();

        await ShouldBeInvalidGrantAsync(await PostRefreshAsync(client, clientId, stolenToken));
        await ShouldBeInvalidGrantAsync(await PostRefreshAsync(client, clientId, thiefToken));
    }

    private async Task RunJobAsync()
    {
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<PruneOAuthTokensJob>().RunOnce(CancellationToken.None);
    }

    private async Task<string> CreateTokenAsync(string status, TimeSpan age, TimeSpan expiresIn, string? authorizationId = null)
    {
        using var scope = factory.Services.CreateScope();
        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictTokenManager>();
        var token = await manager.CreateAsync(new OpenIddictTokenDescriptor
        {
            AuthorizationId = authorizationId,
            Subject = "prune-test",
            Type = TokenTypeIdentifiers.RefreshToken,
            Status = status,
            CreationDate = DateTimeOffset.UtcNow - age,
            ExpirationDate = DateTimeOffset.UtcNow + expiresIn,
        });
        return (await manager.GetIdAsync(token)).ShouldNotBeNull();
    }

    private async Task<string> CreateAuthorizationAsync(string type, string status, TimeSpan age)
    {
        using var scope = factory.Services.CreateScope();
        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictAuthorizationManager>();
        var authorization = await manager.CreateAsync(new OpenIddictAuthorizationDescriptor
        {
            Subject = "prune-test",
            Type = type,
            Status = status,
            CreationDate = DateTimeOffset.UtcNow - age,
        });
        return (await manager.GetIdAsync(authorization)).ShouldNotBeNull();
    }

    private async Task<bool> TokenExistsAsync(string id)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IOpenIddictTokenManager>().FindByIdAsync(id) is not null;
    }

    private async Task<bool> AuthorizationExistsAsync(string id)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IOpenIddictAuthorizationManager>().FindByIdAsync(id) is not null;
    }

    private static IQueryable<OpenIddictEntityFrameworkCoreToken> TokensOf(IdPortalDbContext db, string clientId)
        => db.Set<OpenIddictEntityFrameworkCoreToken>().Where(t => t.Application!.ClientId == clientId);

    private static IQueryable<OpenIddictEntityFrameworkCoreAuthorization> AuthorizationsOf(IdPortalDbContext db, string clientId)
        => db.Set<OpenIddictEntityFrameworkCoreAuthorization>().Where(a => a.Application!.ClientId == clientId);

    /// <summary>Сдвигает в прошлое всё, что выдано клиенту: будто он подключился <paramref name="age"/> назад.</summary>
    private async Task AgeAsync(string clientId, TimeSpan age)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IdPortalDbContext>();
        _ = await TokensOf(db, clientId).ExecuteUpdateAsync(setters => setters
            .SetProperty(t => t.CreationDate, t => t.CreationDate - age)
            .SetProperty(t => t.ExpirationDate, t => t.ExpirationDate - age)
            // Повтор сразу после погашения OpenIddict прощает (RefreshTokenReuseLeeway) и смотрит на эту дату.
            .SetProperty(t => t.RedemptionDate, t => t.RedemptionDate - age));
        _ = await AuthorizationsOf(db, clientId).ExecuteUpdateAsync(setters => setters
            .SetProperty(a => a.CreationDate, a => a.CreationDate - age));
    }

    private string PublishDocument()
    {
        var clientId = $"https://prune-{Guid.NewGuid():N}.example.com/client.json";
        factory.Cimd.Publish(clientId, $$"""
            {
              "client_id": "{{clientId}}",
              "client_name": "Тестовый ассистент",
              "redirect_uris": ["{{RedirectUri}}"],
              "token_endpoint_auth_method": "none"
            }
            """);
        return clientId;
    }

    /// <summary>Подключает приложение как настоящий MCP-клиент и возвращает его refresh-токен.</summary>
    private async Task<string> ConnectAsync(HttpClient client, string clientId)
    {
        var verifier = CreateVerifier();
        var authorize = await client.AuthorizeWithConsentAsync(
            BuildAuthorizeUrl(clientId, verifier), projectIds: [factory.TestProjectId]);
        authorize.StatusCode.ShouldBe(HttpStatusCode.Found);
        var code = System.Web.HttpUtility.ParseQueryString(authorize.Headers.Location!.Query)["code"].ShouldNotBeNull();

        var response = await client.PostAsync("/connect/token", new FormUrlEncodedContent(
        [
            new KeyValuePair<string?, string?>("grant_type", "authorization_code"),
            new KeyValuePair<string?, string?>("code", code),
            new KeyValuePair<string?, string?>("redirect_uri", RedirectUri),
            new KeyValuePair<string?, string?>("client_id", clientId),
            new KeyValuePair<string?, string?>("code_verifier", verifier),
            new KeyValuePair<string?, string?>("resource", McpResource),
        ]));
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("refresh_token").GetString()!;
    }

    /// <summary>Обновляет токены и возвращает новый refresh-токен.</summary>
    private static async Task<string> RefreshAsync(HttpClient client, string clientId, string refreshToken)
    {
        var response = await PostRefreshAsync(client, clientId, refreshToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("refresh_token").GetString()!;
    }

    private static Task<HttpResponseMessage> PostRefreshAsync(HttpClient client, string clientId, string refreshToken)
        => client.PostAsync("/connect/token", new FormUrlEncodedContent(
        [
            new KeyValuePair<string?, string?>("grant_type", "refresh_token"),
            new KeyValuePair<string?, string?>("refresh_token", refreshToken),
            new KeyValuePair<string?, string?>("client_id", clientId),
        ]));

    private static async Task ShouldBeInvalidGrantAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetString().ShouldBe(Errors.InvalidGrant);
    }

    private async Task<HttpClient> LoginAsync()
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var doc = await (await client.GetAsync("/Account/Login")).AsHtmlDocument();
        var fields = doc.GetFormFields();
        fields.Fill("Input.Email", IdPortalApplicationFactory.TestUserEmail);
        fields.Fill("Input.Password", IdPortalApplicationFactory.TestUserPassword);
        _ = await client.PostAsync(doc.GetFormAction("/Account/Login"), new FormUrlEncodedContent(fields!));
        return client;
    }

    private static string BuildAuthorizeUrl(string clientId, string verifier) =>
        $"/connect/authorize?client_id={Uri.EscapeDataString(clientId)}" +
        "&response_type=code" +
        $"&scope={Uri.EscapeDataString(JoinRpgScopes.Read)}" +
        $"&redirect_uri={Uri.EscapeDataString(RedirectUri)}" +
        $"&resource={Uri.EscapeDataString(McpResource)}" +
        $"&code_challenge={Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)))}&code_challenge_method=S256";

    private static string CreateVerifier() => Base64Url(RandomNumberGenerator.GetBytes(32));

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
