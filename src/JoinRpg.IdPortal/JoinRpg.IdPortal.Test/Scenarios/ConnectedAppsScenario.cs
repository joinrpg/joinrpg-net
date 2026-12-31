using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using JoinRpg.DomainTypes;
using JoinRpg.IdPortal.Client.OAuth;
using JoinRpg.IdPortal.OAuthServer;
using JoinRpg.Web.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using OpenIddict.Abstractions;

namespace JoinRpg.IdPortal.Test.Scenarios;

/// <summary>
/// «Подключённые приложения» (#6729): список согласий пользователя и отзыв доступа через сервис и API острова.
/// Сам остров проверяет <see cref="Components.ConnectedAppsPanelTest"/>.
/// Тестовый пользователь общий на всю коллекцию, поэтому тесты смотрят только на свои приложения.
/// </summary>
[Collection("IdPortal")]
public class ConnectedAppsScenario(IdPortalApplicationFactory factory)
{
    private const string PageUrl = "/oauth/applications";
    private const string ListUrl = "/webapi/connected-apps";
    private const string RevokeUrl = "/webapi/connected-apps/revoke";
    private const string RedirectUri = "http://localhost/connected-apps-callback";
    private const string McpResource = $"https://{IdPortalApplicationFactory.MainHost}/mcp";
    private const string ClientName = "Тестовый ассистент";
    /// <summary>Без offline_access: refresh-токен MCP-клиент получает и так.</summary>
    private const string Scope = JoinRpgScopes.Read;

    [Fact]
    public async Task Api_ReturnsAppWithDomainAndProject()
    {
        var (clientId, host) = PublishDocument();
        var client = await LoginAsync();
        _ = await ConnectAsync(client, clientId);

        var app = (await GetAppsFromApiAsync(client)).Where(a => a.CimdHost == host).ShouldHaveSingleItem();

        app.DisplayName.ShouldBe(ClientName);
        app.Scopes.ShouldBe(new OAuthScopeSet { JoinRpgRead = true });
        app.Projects.ShouldBe([new ConnectedAppProjectViewModel(
            factory.TestProjectId, IdPortalApplicationFactory.TestProjectName, ConnectedAppProjectState.Active)]);
        app.IsLongTerm.ShouldBeTrue();
        _ = app.GrantedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task Api_Anonymous_Gets401WithoutRedirect()
    {
        var client = CreateClient();

        (await client.GetAsync(ListUrl)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.PostWebApiAsync(RevokeUrl, new RevokeConnectedAppRequest("any"), antiforgeryToken: null))
            .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ApiRevoke_WithoutAntiforgeryToken_IsRefusedAndRevokesNothing()
    {
        var (clientId, host) = PublishDocument();
        var client = await LoginAsync();
        var tokens = await ConnectAsync(client, clientId);
        var app = (await GetAppsFromApiAsync(client)).Single(a => a.CimdHost == host);

        var response = await client.PostWebApiAsync(
            RevokeUrl, new RevokeConnectedAppRequest(app.ApplicationId), antiforgeryToken: null);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
        (await IsActiveAsync(tokens.AccessToken)).ShouldBeTrue();
    }

    [Fact]
    public async Task Api_OtherUser_NeitherSeesNorRevokesForeignConsent()
    {
        var (clientId, host) = PublishDocument();
        var owner = await LoginAsync();
        var tokens = await ConnectAsync(owner, clientId);
        var app = (await GetAppsFromApiAsync(owner)).Single(a => a.CimdHost == host);
        var stranger = await LoginAsync(IdPortalApplicationFactory.TestPlayerEmail, IdPortalApplicationFactory.TestPlayerPassword);

        (await GetAppsFromApiAsync(stranger)).ShouldNotContain(a => a.CimdHost == host);
        await RevokeFromApiAsync(stranger, app.ApplicationId);

        (await IsActiveAsync(tokens.AccessToken)).ShouldBeTrue();
    }

    [Fact]
    public async Task Page_Anonymous_RedirectsToLogin()
    {
        var response = await CreateClient().GetAsync(PageUrl);

        response.StatusCode.ShouldBe(HttpStatusCode.Found);
        response.Headers.Location!.ToString().ShouldContain("/Account/Login");
    }

    /// <summary>Список приходит вместе со страницей, а не после загрузки WASM.</summary>
    [Fact]
    public async Task Page_IsPrerenderedWithOwnAppsOnly()
    {
        var (clientId, host) = PublishDocument();
        var owner = await LoginAsync();
        _ = await ConnectAsync(owner, clientId);
        var stranger = await LoginAsync(IdPortalApplicationFactory.TestPlayerEmail, IdPortalApplicationFactory.TestPlayerPassword);

        var ownerPage = await owner.GetStringAsync(PageUrl);
        ownerPage.ShouldContain(host);
        WebApiHelpers.IslandStateContains(ownerPage, host).ShouldBeTrue();
        var strangerPage = await stranger.GetStringAsync(PageUrl);
        strangerPage.ShouldNotContain(host);
        WebApiHelpers.IslandStateContains(strangerPage, host).ShouldBeFalse();
    }

    [Fact]
    public async Task List_SeveralConsentsOfOneApp_AreMerged()
    {
        var (clientId, host) = PublishDocument();
        _ = await ConnectAsync(await LoginAsync(), clientId);
        var user = await GetUserIdAsync(IdPortalApplicationFactory.TestUserEmail);
        await InScopeAsync<IOAuthConsentService>(service =>
            service.GrantAsync(clientId, user, [OpenIddictConstants.Scopes.Email], [factory.TestProjectId, 999999]));

        var app = (await GetAppsAsync(user)).Where(a => a.CimdHost == host).ShouldHaveSingleItem();

        app.Scopes.ShouldBe([JoinRpgScopes.Read, OpenIddictConstants.Scopes.Email], ignoreOrder: true);
        app.ProjectIds.ShouldBe(
            [new ProjectIdentification(factory.TestProjectId), new ProjectIdentification(999999)], ignoreOrder: true);
    }

    /// <summary>
    /// Токены привязаны не к согласию, а к ad-hoc авторизации своего входа, поэтому проверяем именно их.
    /// Документ приложения при этом уже недоступен: отозвать доступ нужно уметь и тогда.
    /// </summary>
    [Fact]
    public async Task Revoke_DocumentUnavailable_TokensDieAndConsentIsAskedAgain()
    {
        var (clientId, host) = PublishDocument(out var document);
        var client = await LoginAsync();
        var tokens = await ConnectAsync(client, clientId);
        (await IsActiveAsync(tokens.AccessToken)).ShouldBeTrue();

        factory.Cimd.Unpublish(clientId);
        await RevokeFromApiAsync(client, (await GetAppsFromApiAsync(client)).Single(a => a.CimdHost == host).ApplicationId);
        factory.Cimd.Publish(clientId, document);

        (await IsActiveAsync(tokens.AccessToken)).ShouldBeFalse();
        var refresh = await RefreshAsync(client, clientId, tokens.RefreshToken);
        refresh.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await refresh.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetString().ShouldBe("invalid_grant");

        var authorize = await client.GetAsync(BuildAuthorizeUrl(clientId, CreateVerifier()));
        authorize.StatusCode.ShouldBe(HttpStatusCode.Found);
        authorize.Headers.Location!.ToString().ShouldStartWith("/oauth/consent");
    }

    [Fact]
    public async Task Revoke_DoesNotTouchOtherApps()
    {
        var (revokedId, revokedHost) = PublishDocument();
        var (keptId, keptHost) = PublishDocument();
        var client = await LoginAsync();
        _ = await ConnectAsync(client, revokedId);
        var kept = await ConnectAsync(client, keptId);

        await RevokeAsync(IdPortalApplicationFactory.TestUserEmail, revokedHost);

        (await IsActiveAsync(kept.AccessToken)).ShouldBeTrue();
        var hosts = (await GetAppsAsync(await GetUserIdAsync(IdPortalApplicationFactory.TestUserEmail))).Select(a => a.CimdHost);
        hosts.ShouldContain(keptHost);
        hosts.ShouldNotContain(revokedHost);
    }

    [Fact]
    public async Task OtherUser_NeitherSeesNorRevokesForeignConsent()
    {
        var (clientId, host) = PublishDocument();
        var tokens = await ConnectAsync(await LoginAsync(), clientId);
        var owner = await GetUserIdAsync(IdPortalApplicationFactory.TestUserEmail);
        var stranger = await GetUserIdAsync(IdPortalApplicationFactory.TestResetUserEmail);
        var app = (await GetAppsAsync(owner)).Single(a => a.CimdHost == host);

        (await GetAppsAsync(stranger)).ShouldNotContain(a => a.CimdHost == host);
        await InScopeAsync<IConnectedAppsService>(service => service.RevokeAsync(stranger, app.ApplicationId));

        (await IsActiveAsync(tokens.AccessToken)).ShouldBeTrue();
        (await GetAppsAsync(owner)).ShouldContain(a => a.CimdHost == host);
    }

    /// <summary>Пустой id для OpenIddict — «без фильтра»: отозвался бы доступ у всех приложений сразу.</summary>
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public async Task Revoke_EmptyApplicationId_ThrowsAndRevokesNothing(string applicationId)
    {
        var (clientId, _) = PublishDocument();
        var tokens = await ConnectAsync(await LoginAsync(), clientId);
        var user = await GetUserIdAsync(IdPortalApplicationFactory.TestUserEmail);

        await Should.ThrowAsync<ArgumentException>(() =>
            InScopeAsync<IConnectedAppsService>(service => service.RevokeAsync(user, applicationId)));

        (await IsActiveAsync(tokens.AccessToken)).ShouldBeTrue();
    }

    private static async Task<List<ConnectedAppViewModel>> GetAppsFromApiAsync(HttpClient client)
        => (await client.GetFromJsonAsync<List<ConnectedAppViewModel>>(ListUrl)).ShouldNotBeNull();

    /// <summary>Отзывает доступ так же, как остров: с токеном, который отдала страница.</summary>
    private static async Task RevokeFromApiAsync(HttpClient client, string applicationId)
    {
        var token = await client.GetIslandAntiforgeryTokenAsync(PageUrl);
        var response = await client.PostWebApiAsync(RevokeUrl, new RevokeConnectedAppRequest(applicationId), token);
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private async Task RevokeAsync(string email, string host)
    {
        var user = await GetUserIdAsync(email);
        var app = (await GetAppsAsync(user)).Single(a => a.CimdHost == host);
        await InScopeAsync<IConnectedAppsService>(service => service.RevokeAsync(user, app.ApplicationId));
    }

    private async Task<IReadOnlyList<ConnectedApp>> GetAppsAsync(UserIdentification user)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IConnectedAppsService>().GetConnectedAppsAsync(user);
    }

    private async Task InScopeAsync<TService>(Func<TService, Task> action) where TService : notnull
    {
        using var scope = factory.Services.CreateScope();
        await action(scope.ServiceProvider.GetRequiredService<TService>());
    }

    private async Task<UserIdentification> GetUserIdAsync(string email)
    {
        using var scope = factory.Services.CreateScope();
        var user = await scope.ServiceProvider.GetRequiredService<JoinUserManager>().FindByNameAsync(email);
        return new UserIdentification(user.ShouldNotBeNull().Id);
    }

    private (string ClientId, string Host) PublishDocument() => PublishDocument(out _);

    private (string ClientId, string Host) PublishDocument(out string document)
    {
        var host = $"connected-{Guid.NewGuid():N}.example.com";
        var clientId = $"https://{host}/client.json";
        document = $$"""
            {
              "client_id": "{{clientId}}",
              "client_name": "{{ClientName}}",
              "redirect_uris": ["{{RedirectUri}}"],
              "token_endpoint_auth_method": "none"
            }
            """;
        factory.Cimd.Publish(clientId, document);
        return (clientId, host);
    }

    /// <summary>Подключает приложение как настоящий клиент: вход, согласие с проектом, обмен кода на токены.</summary>
    private async Task<(string AccessToken, string RefreshToken)> ConnectAsync(HttpClient client, string clientId)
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
        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        return (payload.GetProperty("access_token").GetString()!, payload.GetProperty("refresh_token").GetString()!);
    }

    private static Task<HttpResponseMessage> RefreshAsync(HttpClient client, string clientId, string refreshToken)
        => client.PostAsync("/connect/token", new FormUrlEncodedContent(
        [
            new KeyValuePair<string?, string?>("grant_type", "refresh_token"),
            new KeyValuePair<string?, string?>("refresh_token", refreshToken),
            new KeyValuePair<string?, string?>("client_id", clientId),
        ]));

    /// <summary>Спрашивает о токене так же, как Portal на каждом запросе к /mcp.</summary>
    private async Task<bool> IsActiveAsync(string token)
    {
        string secret;
        using (var scope = factory.Services.CreateScope())
        {
            secret = await scope.ServiceProvider.GetRequiredService<IOAuthClientService>()
                .CreateResourceServerAsync(McpResource, "Тестовый resource server");
        }

        var http = factory.CreateClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(
            Encoding.UTF8.GetBytes($"{Uri.EscapeDataString(McpResource)}:{Uri.EscapeDataString(secret)}")));
        var response = await http.PostAsync("/connect/introspect", new FormUrlEncodedContent(
            [new KeyValuePair<string?, string?>("token", token)]));
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("active").GetBoolean();
    }

    private HttpClient CreateClient()
        => factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private async Task<HttpClient> LoginAsync(
        string email = IdPortalApplicationFactory.TestUserEmail,
        string password = IdPortalApplicationFactory.TestUserPassword)
    {
        var client = CreateClient();
        var doc = await (await client.GetAsync("/Account/Login")).AsHtmlDocument();
        var fields = doc.GetFormFields();
        fields.Fill("Input.Email", email);
        fields.Fill("Input.Password", password);
        _ = await client.PostAsync(doc.GetFormAction("/Account/Login"), new FormUrlEncodedContent(fields!));
        return client;
    }

    private static string BuildAuthorizeUrl(string clientId, string verifier) =>
        $"/connect/authorize?client_id={Uri.EscapeDataString(clientId)}" +
        "&response_type=code" +
        $"&scope={Uri.EscapeDataString(Scope)}" +
        $"&redirect_uri={Uri.EscapeDataString(RedirectUri)}" +
        $"&resource={Uri.EscapeDataString(McpResource)}" +
        $"&code_challenge={Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)))}&code_challenge_method=S256";

    private static string CreateVerifier() => Base64Url(RandomNumberGenerator.GetBytes(32));

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
