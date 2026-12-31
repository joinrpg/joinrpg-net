using Bunit;
using JoinRpg.IdPortal.Client.OAuthAdmin;
using JoinRpg.IdPortal.OAuthServer;
using Microsoft.AspNetCore.Components;
using OpenIddict.Abstractions;

namespace JoinRpg.IdPortal.Test.Components;

/// <summary>
/// Формы админки OAuth-клиентов. Острова отправляются через bUnit, а клиент сохраняется в тестовую БД
/// серверной реализацией <see cref="IOAuthClientsClient"/>; сам API проверяет <see cref="Scenarios.OAuthClientsAdminApiScenario"/>.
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

        _ = Services.AddSingleton(scope.ServiceProvider.GetRequiredService<IOAuthClientsClient>());
        JSInterop.Mode = JSRuntimeMode.Loose;
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
    }

    /// <summary>Если форма не прочитает scope клиента, сохранение молча отнимет у него это право.</summary>
    [Fact]
    public async Task Edit_SavedWithoutChanges_KeepsAllJoinRpgScopes()
    {
        _ = await clientService.CreateClientAsync(
            clientId, "Клиент", [new Uri(RedirectUri)], OAuthClientType.Public, JoinRpgScopes.All, allowRefreshToken: true);

        var cut = Render<OAuthClientEditForm>(p => p.Add(c => c.ClientId, clientId));
        await cut.WaitForElement("form", TimeSpan.FromSeconds(10)).SubmitAsync();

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

        var cut = Render<OAuthClientEditForm>(p => p.Add(c => c.ClientId, clientId));
        await cut.WaitForElement("form", TimeSpan.FromSeconds(10)).SubmitAsync();

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("обновлён"));
        var application = (await manager.FindByClientIdAsync(clientId)).ShouldNotBeNull();
        (await manager.GetPostLogoutRedirectUrisAsync(application)).ShouldBe([postLogoutUri]);
        (await manager.HasPermissionAsync(application, OpenIddictConstants.Permissions.Endpoints.EndSession)).ShouldBeTrue();
    }

    /// <summary>Незакодированный id обрезался бы на «&amp;», и открылся бы другой клиент.</summary>
    [Fact]
    public async Task List_EditLink_EncodesUrlClientId()
    {
        var urlId = $"https://example.com/{clientId}?a=1&b=2";
        _ = await clientService.CreateResourceServerAsync(urlId, displayName: null);

        var cut = Render<OAuthClientsPanel>();

        cut.WaitForElements("tbody tr", TimeSpan.FromSeconds(10)).Single(row => row.TextContent.Contains(urlId))
            .QuerySelector("a[href^='/admin/oauthclients/edit']")!.GetAttribute("href")
            .ShouldBe($"/admin/oauthclients/edit?clientId=https%3A%2F%2Fexample.com%2F{clientId}%3Fa%3D1%26b%3D2");
    }

    [Theory]
    [InlineData(JoinRpgScopes.CommentsWrite)]
    [InlineData(JoinRpgScopes.PlotsWrite)]
    public async Task Create_WriteScopeChecked_GrantsOnlyThatScope(string writeScope)
    {
        var cut = await SubmitCreateFormAsync(writeScope);

        cut.WaitForAssertion(() => cut.FindAll("form").ShouldBeEmpty());
        (await GetScopesAsync()).ShouldBe([writeScope]);
    }

    /// <summary>Отказ сервера не должен стирать заполненную форму.</summary>
    [Fact]
    public async Task Create_Refused_ShowsReasonAndKeepsForm()
    {
        var cut = await SubmitCreateFormAsync("openid", JoinRpgScopes.Read);

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Нельзя одновременно выдавать scope"));
        cut.Find("input[name$='ClientId']").GetAttribute("value").ShouldBe(clientId);
        (await manager.FindByClientIdAsync(clientId)).ShouldBeNull();
    }

    private async Task<IRenderedComponent<OAuthClientCreateForm>> SubmitCreateFormAsync(params string[] scopes)
    {
        var cut = Render<OAuthClientCreateForm>();
        await cut.Find("input[name$='ClientId']").ChangeAsync(new ChangeEventArgs { Value = clientId });
        await cut.Find("textarea[name$='RedirectUris']").ChangeAsync(new ChangeEventArgs { Value = RedirectUri });
        foreach (var scopeName in scopes)
        {
            await cut.FindAll("label").Single(l => l.TextContent.Contains(scopeName))
                .QuerySelector("input[type=checkbox]")!.ChangeAsync(new ChangeEventArgs { Value = true });
        }
        await cut.Find("form").SubmitAsync();
        return cut;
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
