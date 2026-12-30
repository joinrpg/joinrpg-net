using System.Net;
using System.Text.Json;
using JoinRpg.Common.WebInfrastructure;
using JoinRpg.IntegrationTest.TestInfrastructure;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Server;

namespace JoinRpg.IntegrationTest.Scenarios;

/// <summary>
/// То, что MCP-клиент видит до того, как у него появился токен: метаданные ресурса
/// (RFC 9728) и challenge на 401. Оба огреха, которые чинит этот набор, были найдены
/// запросами к dev — юнит-тест на объект настроек их бы не поймал, потому что проблема
/// ровно в том, что уезжает по HTTP.
/// </summary>
public class McpMetadataTests : IAsyncLifetime
{
    private readonly McpEnabledApplicationFactory factory = new();

    public Task InitializeAsync() => ((IAsyncLifetime)factory).InitializeAsync();

    public Task DisposeAsync() => ((IAsyncLifetime)factory).DisposeAsync();

    [Theory]
    [InlineData("/.well-known/oauth-protected-resource")]
    // RFC 9728 §3: клиенту advertise'ится URL с путём ресурса в суффиксе — именно его он и дёрнет.
    [InlineData("/.well-known/oauth-protected-resource/mcp")]
    public async Task ResourceMetadata_ListsScopesClientMustRequest(string path)
    {
        var client = factory.CreateClient();

        var metadata = await client.GetFromJsonAsync<JsonElement>(path);

        var scopes = metadata.GetProperty("scopes_supported")
            .EnumerateArray().Select(x => x.GetString()).ToList();

        // Пустой список означал бы, что клиент не знает, какие scope просить у IdPortal.
        // А лишнего тут быть не должно. Клиент запрашивает всё, что мы объявили, и если IdPortal
        // такого scope не знает, падает весь вход целиком (invalid_scope).
        scopes.ShouldBe(
            ["joinrpg.read", "joinrpg.characters.write", "joinrpg.comments.write", "joinrpg.plots.write"], ignoreOrder: true);
    }

    [Fact]
    public async Task Challenge_HasSingleWwwAuthenticate_PointingAtResourceMetadata()
    {
        var client = factory.CreateClient();

        var response = await client.PostAsync("/mcp", JsonContent.Create(new
        {
            jsonrpc = "2.0",
            id = 1,
            method = "initialize",
        }));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        // Раньше заголовков было два: голый Bearer от OpenIddict и Bearer с resource_metadata
        // от MCP. Клиент, читающий первый, не находил указателя на метаданные.
        var challenges = response.Headers.WwwAuthenticate.ToList();
        challenges.Count.ShouldBe(1);
        challenges[0].Parameter.ShouldNotBeNull();
        challenges[0].Parameter!.ShouldContain("resource_metadata");
    }

    /// <summary>
    /// Адрес MCP-сервера, открытый в браузере, — не сбой сайта (#6887): человек видит пояснение.
    /// Статус при этом остаётся 405, его ждут MCP-клиенты.
    /// </summary>
    [Theory]
    [InlineData("text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8")]
    [InlineData("text/event-stream")]
    public async Task Get_IsMethodNotAllowed_WithConnectionHelp(string accept)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/mcp");
        request.Headers.Add("Accept", accept);

        var response = await factory.CreateClient().SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.MethodNotAllowed);
        response.Content.Headers.Allow.ShouldBe(["POST"]);
        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("text/html");
        (await response.Content.ReadAsStringAsync()).ShouldContain("https://docs.joinrpg.ru/ai_assistants/connect.html");
    }

    /// <summary>Список инструментов виден без входа и берётся из настоящего контейнера, со всеми инструментами.</summary>
    [Fact]
    public async Task ToolsPage_IsPublic_AndListsAllTools()
    {
        var response = await factory.CreateClient().GetAsync("/mcp/tools");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var html = await response.Content.ReadAsStringAsync();
        var tools = factory.Services.GetServices<McpServerTool>().Select(tool => tool.ProtocolTool.Name).ToList();
        tools.ShouldNotBeEmpty();
        tools.ShouldAllBe(name => html.Contains($"<code>{name}</code>"));
    }

    /// <summary>Агент, который нашёл API раньше MCP-сервера, узнаёт о сервере из описания API.</summary>
    [Fact]
    public async Task OpenApi_PointsAgentsToMcp()
    {
        var hostNames = factory.Services.GetRequiredService<IOptions<JoinRpgHostNamesOptions>>().Value;

        var document = await factory.CreateClient().GetFromJsonAsync<JsonElement>("/openapi/v1.json");

        var description = document.GetProperty("info").GetProperty("description").GetString().ShouldNotBeNull();
        description.ShouldContain($"https://{hostNames.MainHost}/mcp`");
        description.ShouldContain("https://docs.joinrpg.ru/ai_assistants/connect.html");
    }

    [Fact]
    public void Robots_HideEndpoint_ButNotToolsPage()
    {
        // Настройка, а не сам /robots.txt: хост в тестах не главный, и там закрыт весь сайт.
        var disallowed = factory.Services.GetRequiredService<IOptions<RobotsTxtOptions>>().Value.DisallowedPaths;

        disallowed.ShouldContain("/mcp$");
        disallowed.ShouldNotContain("/mcp");
    }
}
