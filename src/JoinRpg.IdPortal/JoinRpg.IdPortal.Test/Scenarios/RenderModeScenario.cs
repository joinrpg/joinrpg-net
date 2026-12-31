using System.Net;
using System.Reflection;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Mvc.Testing;

namespace JoinRpg.IdPortal.Test.Scenarios;

/// <summary>
/// Circuit Blazor Server живёт в памяти пода, и с ним IdPortal нельзя развернуть больше чем в один под
/// без sticky-сессий (manifests/base/id-portal-deployment.yaml). Интерактив — только острова WebAssembly
/// (#6732); тесты сторожат, чтобы Blazor Server не вернулся.
/// </summary>
[Collection("IdPortal")]
public class RenderModeScenario(IdPortalApplicationFactory factory)
{
    /// <summary>Маркер, который Blazor вставляет в HTML для компонента с интерактивным render mode.</summary>
    private const string ServerComponentMarker = "\"type\":\"server\"";

    [Fact]
    public void BlazorServerHub_IsNotMapped()
    {
        var routes = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>().Select(e => e.RoutePattern.RawText!.TrimStart('/')).ToList();

        // Иначе пустой список маршрутов прошёл бы проверку.
        routes.ShouldContain("admin/oauthclients");
        routes.ShouldNotContain(route => route.StartsWith("_blazor", StringComparison.Ordinal));
    }

    /// <summary>
    /// Без поддержки на сервере такой компонент упадёт только при открытии страницы. Режим, заданный
    /// в месте вызова (<c>@rendermode="InteractiveServer"</c>), здесь не виден.
    /// </summary>
    [Fact]
    public void NoComponent_DeclaresServerRenderMode()
    {
        Type[] assemblyMarkers = [typeof(JoinRpg.IdPortal.Components.App), typeof(JoinRpg.IdPortal.Client._Imports)];

        assemblyMarkers.SelectMany(marker => marker.Assembly.GetTypes())
            .Where(type => type.GetCustomAttribute<RenderModeAttribute>()?.Mode is InteractiveServerRenderMode or InteractiveAutoRenderMode)
            .ShouldBeEmpty();
    }

    /// <summary>Аватарка есть в MainLayout, то есть на каждой странице вошедшего пользователя.</summary>
    [Fact]
    public async Task Home_WhenAuthenticated_RendersAvatarWithoutServerCircuit()
    {
        var client = await LoginAsync();

        var response = await client.GetAsync("/");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        var html = await response.Content.ReadAsStringAsync();

        // Аватарка нарисовалась — значит статического рендера компоненту хватает.
        var doc = await response.AsHtmlDocument();
        doc.DocumentNode.SelectSingleNode("//div[@class='user-info']//img").ShouldNotBeNull();

        html.ShouldNotContain(ServerComponentMarker);
    }

    private async Task<HttpClient> LoginAsync()
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = true });

        var loginPage = await client.GetAsync("/Account/Login");
        var doc = await loginPage.AsHtmlDocument();
        var fields = doc.GetFormFields();
        fields.Fill("Input.Email", IdPortalApplicationFactory.TestUserEmail);
        fields.Fill("Input.Password", IdPortalApplicationFactory.TestUserPassword);
        await client.PostAsync(doc.GetFormAction("/Account/Login"), new FormUrlEncodedContent(fields!));

        return client;
    }
}
