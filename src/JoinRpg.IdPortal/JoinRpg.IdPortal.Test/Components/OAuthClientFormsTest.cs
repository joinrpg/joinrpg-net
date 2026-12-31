using Bunit;
using JoinRpg.IdPortal.Components.Pages.Admin;
using JoinRpg.IdPortal.OAuthServer;
using JoinRpg.Web.Identity;
using Microsoft.AspNetCore.Components;
using OpenIddict.Abstractions;

namespace JoinRpg.IdPortal.Test.Components;

/// <summary>
/// Галочки scope в админке OAuth-клиентов. Страницы интерактивные, поэтому форма отправляется через
/// bUnit, а клиент сохраняется настоящим сервисом в тестовую БД.
/// </summary>
[Collection("IdPortal")]
public class OAuthClientFormsTest : BunitContext
{
    private const string RedirectUri = "https://example.com/callback";

    private readonly IServiceScope scope;
    private readonly IOAuthClientService clientService;
    private readonly IOpenIddictApplicationManager manager;
    private readonly string clientId = $"test-form-{Guid.NewGuid():N}";

    public OAuthClientFormsTest(IdPortalApplicationFactory factory)
    {
        scope = factory.Services.CreateScope();
        clientService = scope.ServiceProvider.GetRequiredService<IOAuthClientService>();
        manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();

        _ = Services.AddSingleton(clientService);
        _ = Services.AddSingleton(manager);
        _ = AddAuthorization().SetAuthorized("admin").SetRoles(Security.AdminRoleName);
        JSInterop.Mode = JSRuntimeMode.Loose;
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));
    }

    /// <summary>Если форма не прочитает scope клиента, сохранение молча отнимет у него это право.</summary>
    [Fact]
    public async Task Edit_SavedWithoutChanges_KeepsAllJoinRpgScopes()
    {
        _ = await clientService.CreateClientAsync(
            clientId, "Клиент", [new Uri(RedirectUri)], OAuthClientType.Public, JoinRpgScopes.All, allowRefreshToken: true);

        var cut = Render<OAuthClientEdit>(p => p.Add(c => c.ClientId, clientId));
        await cut.Find("form").SubmitAsync();

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("обновлён"));
        (await GetScopesAsync()).ShouldBe(JoinRpgScopes.All, ignoreOrder: true);
    }

    /// <summary>Форма об адресах возврата после выхода не знает и не должна их стирать (#6380).</summary>
    [Fact]
    public async Task Edit_FormUnawareOfPostLogout_KeepsUrisAndPermission()
    {
        const string postLogoutUri = "https://example.com/signout-callback";
        _ = await clientService.CreateClientAsync(
            clientId, "Клиент", [new Uri(RedirectUri)], OAuthClientType.Confidential, [OpenIddictConstants.Scopes.OpenId],
            allowRefreshToken: false, postLogoutRedirectUris: [new Uri(postLogoutUri)]);

        var cut = Render<OAuthClientEdit>(p => p.Add(c => c.ClientId, clientId));
        await cut.Find("form").SubmitAsync();

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("обновлён"));
        var application = (await manager.FindByClientIdAsync(clientId)).ShouldNotBeNull();
        (await manager.GetPostLogoutRedirectUrisAsync(application)).ShouldBe([postLogoutUri]);
        (await manager.HasPermissionAsync(application, OpenIddictConstants.Permissions.Endpoints.EndSession)).ShouldBeTrue();
    }

    [Theory]
    [InlineData(JoinRpgScopes.CommentsWrite)]
    [InlineData(JoinRpgScopes.PlotsWrite)]
    public async Task Create_WriteScopeChecked_GrantsOnlyThatScope(string writeScope)
    {
        var cut = Render<OAuthClientCreate>();
        await cut.Find("input[name$='ClientId']").ChangeAsync(new ChangeEventArgs { Value = clientId });
        await cut.Find("textarea[name$='RedirectUris']").ChangeAsync(new ChangeEventArgs { Value = RedirectUri });
        await cut.FindAll("label").Single(l => l.TextContent.Contains(writeScope))
            .QuerySelector("input[type=checkbox]")!.ChangeAsync(new ChangeEventArgs { Value = true });
        await cut.Find("form").SubmitAsync();

        cut.WaitForAssertion(() => cut.FindAll("form").ShouldBeEmpty());
        (await GetScopesAsync()).ShouldBe([writeScope]);
    }

    /// <summary>Scope joinrpg.* из прав клиента: offline_access добавляется отдельно, от галочки refresh token.</summary>
    private async Task<string[]> GetScopesAsync()
    {
        var application = await manager.FindByClientIdAsync(clientId);
        var permissions = await manager.GetPermissionsAsync(application.ShouldNotBeNull());
        const string prefix = OpenIddictConstants.Permissions.Prefixes.Scope;
        return [.. permissions
            .Where(p => p.StartsWith(prefix, StringComparison.Ordinal))
            .Select(p => p[prefix.Length..])
            .Where(JoinRpgScopes.IsJoinRpgScope)];
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            scope.Dispose();
        }
        base.Dispose(disposing);
    }
}
