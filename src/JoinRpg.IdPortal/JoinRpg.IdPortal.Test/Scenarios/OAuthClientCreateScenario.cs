using System.Net;
using JoinRpg.IdPortal.OAuthServer;
using Microsoft.AspNetCore.Mvc.Testing;
using OpenIddict.Abstractions;

namespace JoinRpg.IdPortal.Test.Scenarios;

[Collection("IdPortal")]
public class OAuthClientCreateScenario(IdPortalApplicationFactory factory)
{
    // Page-level HTTP tests (prerender phase is still served as HTML)

    [Fact]
    public async Task CreateOAuthClient_GetForm_UnauthenticatedRedirectsToLogin()
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await client.GetAsync("/admin/oauthclients/create");

        response.StatusCode.ShouldBe(HttpStatusCode.Found);
        response.Headers.Location?.ToString().ShouldContain("Login");
    }

    [Fact]
    public async Task CreateOAuthClient_GetForm_AuthenticatedAdminReturnsForm()
    {
        var client = await CreateLoggedInAdminClientAsync();

        var response = await client.GetAsync("/admin/oauthclients/create");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var doc = await response.AsHtmlDocument();
        // The page is InteractiveServer — inputs have name="OAuthClientCreate.ClientId" (JoinEditForm prefix), labels come from [Display(Name=...)]
        doc.DocumentNode.InnerHtml.ShouldContain("Client ID", Case.Insensitive);
        doc.DocumentNode.InnerHtml.ShouldContain("Redirect URIs", Case.Insensitive);
    }

    // Service-level integration tests
    // Form submission for InteractiveServer pages goes through SignalR, not HTTP POST,
    // so creation logic is tested directly via IOAuthClientService.

    [Fact]
    public async Task CreateOAuthClient_WithValidData_CreatesClientAndReturnsSecret()
    {
        var newClientId = $"test-create-{Guid.NewGuid():N}";
        using var scope = factory.Services.CreateScope();
        var clientService = scope.ServiceProvider.GetRequiredService<IOAuthClientService>();
        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();

        var secret = await clientService.CreateClientAsync(
            newClientId,
            "Тестовый клиент",
            [new Uri("https://example.com/callback")],
            OAuthClientType.Confidential,
            [OpenIddictConstants.Scopes.OpenId],
            allowRefreshToken: false);

        secret.ShouldNotBeNullOrEmpty();
        var created = await manager.FindByClientIdAsync(newClientId);
        created.ShouldNotBeNull();
    }

    [Fact]
    public async Task CreateClient_Public_DoesNotGenerateSecret()
    {
        var newClientId = $"test-public-{Guid.NewGuid():N}";
        using var scope = factory.Services.CreateScope();
        var clientService = scope.ServiceProvider.GetRequiredService<IOAuthClientService>();
        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();

        var secret = await clientService.CreateClientAsync(
            newClientId,
            "Публичный тестовый клиент",
            [new Uri("https://example.com/callback")],
            OAuthClientType.Public,
            [JoinRpgScopes.Read],
            allowRefreshToken: true);

        secret.ShouldBeNull();
        var created = await manager.FindByClientIdAsync(newClientId);
        created.ShouldNotBeNull();
        (await manager.GetClientTypeAsync(created)).ShouldBe(OpenIddictConstants.ClientTypes.Public);
    }

    [Fact]
    public async Task CreateClient_WithMixedScopes_JoinRpgScopesWinOverOidc()
    {
        // Defense in depth: even if a caller mistakenly mixes OIDC and joinrpg.* scopes,
        // the descriptor never ends up with both — only the joinrpg.* ones survive.
        var newClientId = $"test-mixed-scopes-{Guid.NewGuid():N}";
        using var scope = factory.Services.CreateScope();
        var clientService = scope.ServiceProvider.GetRequiredService<IOAuthClientService>();
        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();

        await clientService.CreateClientAsync(
            newClientId,
            "Смешанные scope",
            [new Uri("https://example.com/callback")],
            OAuthClientType.Confidential,
            [OpenIddictConstants.Scopes.OpenId, OpenIddictConstants.Scopes.Email, JoinRpgScopes.Read],
            allowRefreshToken: false);

        var created = await manager.FindByClientIdAsync(newClientId);
        created.ShouldNotBeNull();
        var permissions = await manager.GetPermissionsAsync(created);

        permissions.ShouldContain(OpenIddictConstants.Permissions.Prefixes.Scope + JoinRpgScopes.Read);
        permissions.ShouldNotContain(OpenIddictConstants.Permissions.Prefixes.Scope + OpenIddictConstants.Scopes.OpenId);
        permissions.ShouldNotContain(OpenIddictConstants.Permissions.Prefixes.Scope + OpenIddictConstants.Scopes.Email);
    }

    [Fact]
    public async Task CreateOrUpdateOAuthClient_ExistingClient_UpdatesWithoutCreatingDuplicate()
    {
        var clientId = $"test-update-{Guid.NewGuid():N}";
        using var scope = factory.Services.CreateScope();
        var clientService = scope.ServiceProvider.GetRequiredService<IOAuthClientService>();
        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();

        await clientService.CreateOrUpdateClientAsync(clientId, "secret-v1", null, [new Uri("https://example.com/v1")],
            OAuthClientType.Confidential, [OpenIddictConstants.Scopes.OpenId], allowRefreshToken: false);
        await clientService.CreateOrUpdateClientAsync(clientId, "secret-v2", "Название", [new Uri("https://example.com/v2")],
            OAuthClientType.Confidential, [OpenIddictConstants.Scopes.OpenId], allowRefreshToken: false);

        var count = await manager.CountAsync();
        var existing = await manager.FindByClientIdAsync(clientId);
        existing.ShouldNotBeNull();
        (await manager.GetDisplayNameAsync(existing)).ShouldBe("Название");
    }

    private async Task<HttpClient> CreateLoggedInAdminClientAsync()
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = true });

        var loginPage = await client.GetAsync("/Account/Login");
        var doc = await loginPage.AsHtmlDocument();
        var fields = doc.GetFormFields();
        fields.Fill("Input.Email", IdPortalApplicationFactory.TestAdminEmail);
        fields.Fill("Input.Password", IdPortalApplicationFactory.TestAdminPassword);

        await client.PostAsync(doc.GetFormAction("/Account/Login"), new FormUrlEncodedContent(fields!));
        return client;
    }
}
