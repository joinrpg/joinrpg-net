using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.WebInfrastructure;
using JoinRpg.Dal.Impl;
using JoinRpg.Data.Interfaces;
using JoinRpg.DataModel;
using JoinRpg.DomainTypes;
using JoinRpg.IntegrationTest.TestInfrastructure;
using JoinRpg.Services.Interfaces;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Client;
using ModelContextProtocol.Extensions.Skills;
using ModelContextProtocol.Protocol;

namespace JoinRpg.IntegrationTest.Scenarios;

/// <summary>
/// Scope токена на живом /mcp: писать комментарии можно только с <c>joinrpg.comments.write</c>, а читать — как раньше
/// (ADR012 §4). От IdPortal здесь подделаны только ответы, см. <see cref="FakeIdPortalHandler"/>.
/// </summary>
public class McpScopeScenario : IAsyncLifetime
{
    private const string ReadScope = "joinrpg.read";
    private const string WriteScope = "joinrpg.read joinrpg.comments.write";

    private readonly FakeIdPortalApplicationFactory factory = new();
    private UserIdentification masterId = null!;
    private ProjectIdentification projectId = null!;
    private ProjectDiscussionIdentification discussionId = null!;

    public async Task InitializeAsync()
    {
        await ((IAsyncLifetime)factory).InitializeAsync();

        using var scope = factory.Services.CreateScope();
        masterId = await TestUserProjectHelpers.CreateTestUserAsync(scope.ServiceProvider);
        projectId = await TestUserProjectHelpers.CreateProjectAsync(scope.ServiceProvider, masterId);
        var threadId = await factory.Services.RunAsAsync(masterId, async sp =>
        {
            var projectInfo = await sp.GetRequiredService<IProjectMetadataRepository>().GetProjectMetadata(projectId);
            return await sp.GetRequiredService<IForumService>().CreateThread(
                projectInfo.GroupTree.RootGroupId, "Тема", "Первый в теме", hideFromUser: false, emailEverybody: false);
        });
        discussionId = new ProjectDiscussionIdentification(projectId, scope.ServiceProvider.GetRequiredService<MyDbContext>().Set<ForumThread>()
            .Where(thread => thread.ForumThreadId == threadId.ThreadId)
            .Select(thread => thread.CommentDiscussionId)
            .Single());
    }

    public Task DisposeAsync() => ((IAsyncLifetime)factory).DisposeAsync();

    [Fact]
    public async Task WithoutWriteScope_AddCommentGets403_AndReadingWorks()
    {
        var token = factory.Tokens.Issue(masterId, ReadScope, projectId);

        var response = await PostToolCall(token, "add_comment");

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        response.Headers.GetValues("WWW-Authenticate").ShouldHaveSingleItem().ShouldBe(
            "Bearer error=\"insufficient_scope\", scope=\"joinrpg.read joinrpg.comments.write\", "
            + "resource_metadata=\"http://localhost/.well-known/oauth-protected-resource/mcp\"");
        // Не HTML-страница ошибки, которой сайт подменяет пустые ответы.
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("id").GetInt32().ShouldBe(7);
        body.GetProperty("error").GetProperty("message").GetString().ShouldNotBeNull().ShouldContain("joinrpg.comments.write");

        await using var client = await Connect(token);
        (await client.ListToolsAsync()).Select(tool => tool.Name).ShouldContain("add_comment");
        (await GetTexts(client)).ShouldBe(["Первый в теме"]);
    }

    [Fact]
    public async Task WithWriteScope_AddsMarkedComment()
    {
        await using var client = await Connect(factory.Tokens.Issue(masterId, WriteScope, projectId));

        var result = await client.CallToolAsync("add_comment", AddCommentArguments());

        result.IsError.ShouldNotBe(true, GetText(result));
        (await GetTexts(client)).ShouldBe(["Первый в теме", "Второй\n\n*Написано с помощью ИИ*"]);

        // Ссылка на обсуждение приходит сразу, и та же — из get_links.
        using var added = JsonDocument.Parse(GetText(result));
        var discussionUrl = added.RootElement.GetProperty("discussionUrl").GetString().ShouldNotBeNull();
        discussionUrl.ShouldEndWith($"/{projectId.Value}/goto/discussion/{discussionId.DiscussionId}");

        var links = await client.CallToolAsync(
            "get_links", new Dictionary<string, object?> { ["ids"] = new[] { discussionId.ToString() } });
        links.IsError.ShouldNotBe(true, GetText(links));
        using var linksJson = JsonDocument.Parse(GetText(links));
        linksJson.RootElement[0].GetProperty("url").GetString().ShouldBe(discussionUrl);
    }

    /// <summary>Отказ домена доходит до модели с причиной, а не общими словами SDK.</summary>
    [Fact]
    public async Task DomainRefusal_IsExplained()
    {
        await using var client = await Connect(factory.Tokens.Issue(masterId, WriteScope, projectId));

        var arguments = AddCommentArguments();
        var unknownComment = new ProjectCommentIdentification(projectId, int.MaxValue).ToString();
        arguments["parentCommentId"] = unknownComment;
        var result = await client.CallToolAsync("add_comment", arguments);

        result.IsError.ShouldBe(true);
        GetText(result).ShouldContain($"нет комментария {unknownComment}");
    }

    /// <summary>Право на комментарии создавать персонажей не даёт, а со своим правом персонаж создаётся и читается.</summary>
    [Fact]
    public async Task CreateCharacter_NeedsItsOwnScope()
    {
        var refused = await PostToolCall(factory.Tokens.Issue(masterId, WriteScope, projectId), "create_character");
        refused.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        refused.Headers.GetValues("WWW-Authenticate").ShouldHaveSingleItem()
            .ShouldContain("scope=\"joinrpg.read joinrpg.characters.write\"");

        await using var client = await Connect(
            factory.Tokens.Issue(masterId, "joinrpg.read joinrpg.characters.write", projectId));

        var arguments = new Dictionary<string, object?>
        {
            ["projectId"] = projectId.ToString(),
            ["characterType"] = "Slot",
            ["characterVisibility"] = "Private",
            ["fields"] = Array.Empty<object>(),
            ["slotLimit"] = 3,
        };
        var withoutName = await client.CallToolAsync("create_character", arguments);
        withoutName.IsError.ShouldBe(true);
        GetText(withoutName).ShouldContain("не заполнены обязательные поля: поле «Имя персонажа»");

        var overview = await client.CallToolAsync(
            "get_project_overview", new Dictionary<string, object?> { ["projectId"] = projectId.ToString() });
        using var overviewJson = JsonDocument.Parse(GetText(overview));
        var nameFieldId = overviewJson.RootElement.GetProperty("fields").EnumerateArray()
            .Single(field => field.TryGetProperty("isNameField", out _))
            .GetProperty("projectFieldId").GetString();
        arguments["fields"] = new[] { new { fieldId = nameFieldId, value = "Маг" } };

        var result = await client.CallToolAsync("create_character", arguments);

        result.IsError.ShouldNotBe(true, GetText(result));
        using var json = JsonDocument.Parse(GetText(result));
        var character = json.RootElement;
        character.GetProperty("characterType").GetString().ShouldBe("Slot");
        character.GetProperty("characterVisibility").GetString().ShouldBe("Private");
        character.GetProperty("characterName").GetString().ShouldBe("Маг");
        character.GetProperty("slotLimit").GetInt32().ShouldBe(3);
        var characterId = CharacterIdentification.Parse(character.GetProperty("characterId").GetString()!, null);
        character.GetProperty("detailsUrl").GetString().ShouldNotBeNull()
            .ShouldEndWith($"/{projectId.Value}/character/{characterId.CharacterId}/details");

        // Тем же правом персонажа и правят.
        var updateArguments = new Dictionary<string, object?>
        {
            ["characterId"] = characterId.ToString(),
            ["fields"] = new[] { new { fieldId = nameFieldId, value = "Чародей" } },
        };
        var updated = await client.CallToolAsync("update_character_fields", updateArguments);
        updated.IsError.ShouldNotBe(true, GetText(updated));
        using var updatedJson = JsonDocument.Parse(GetText(updated));
        updatedJson.RootElement.GetProperty("characterName").GetString().ShouldBe("Чародей");

        updateArguments["fields"] = new[] { new { fieldId = nameFieldId, value = "" } };
        var cleared = await client.CallToolAsync("update_character_fields", updateArguments);
        cleared.IsError.ShouldBe(true);
        GetText(cleared).ShouldContain("это поле очистить нельзя");

        var unknownCharacter = new CharacterIdentification(projectId, int.MaxValue).ToString();
        updateArguments["characterId"] = unknownCharacter;
        var unknown = await client.CallToolAsync("update_character_fields", updateArguments);
        unknown.IsError.ShouldBe(true);
        GetText(unknown).ShouldContain($"персонажа {unknownCharacter} нет");
    }

    [Fact]
    public async Task UpdatePlot_NeedsItsOwnScope_AndMarksSummary()
    {
        var plotFolderId = await factory.Services.RunAsAsync(masterId, sp =>
            sp.GetRequiredService<IPlotService>().CreatePlotFolder(projectId, "Заговор #двор", "Дописать", "Старое"));

        var refused = await PostToolCall(factory.Tokens.Issue(masterId, WriteScope, projectId), "update_plot");
        refused.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        refused.Headers.GetValues("WWW-Authenticate").ShouldHaveSingleItem()
            .ShouldContain("error=\"insufficient_scope\", scope=\"joinrpg.read joinrpg.plots.write\"");

        await using var client = await Connect(factory.Tokens.Issue(masterId, "joinrpg.read joinrpg.plots.write", projectId));

        var arguments = new Dictionary<string, object?>
        {
            ["plotFolderId"] = plotFolderId.ToString(),
            ["summary"] = "Новое",
            ["todo"] = "",
        };
        // Второй такой же вызов ничего не меняет, в том числе не ставит вторую пометку.
        for (var i = 0; i < 2; i++)
        {
            var result = await client.CallToolAsync("update_plot", arguments);

            result.IsError.ShouldNotBe(true, GetText(result));
            using var json = JsonDocument.Parse(GetText(result));
            var plot = json.RootElement;
            plot.GetProperty("title").GetString().ShouldBe("Заговор");
            plot.GetProperty("tags").EnumerateArray().Select(tag => tag.GetString()).ShouldBe(["двор"]);
            plot.GetProperty("summary").GetString().ShouldBe("Обновлено с помощью ИИ-ассистента\n\nНовое");
            plot.TryGetProperty("todo", out _).ShouldBeFalse();
            plot.GetProperty("plotUrl").GetString().ShouldNotBeNull()
                .ShouldEndWith($"/{projectId.Value}/plots/{plotFolderId.PlotFolderId}");
        }

        arguments["title"] = "Бал #двор";
        var badTitle = await client.CallToolAsync("update_plot", arguments);
        badTitle.IsError.ShouldBe(true);
        GetText(badTitle).ShouldContain("Сюжет не изменён: ");
    }

    /// <summary>Скиллы доступны и с одним чтением. Claude загружает их только с ревизией протокола 2026-07-28.</summary>
    [Fact]
    public async Task Skills_AreServedWithReadScope()
    {
        await using var client = await Connect(factory.Tokens.Issue(masterId, ReadScope, projectId));

        client.NegotiatedProtocolVersion.ShouldBe("2026-07-28");
#pragma warning disable MCPEXP005 // API скиллов в SDK экспериментальный
        client.ServerCapabilities.SupportsSkills().ShouldBeTrue();
        var skill = (await client.ListSkillsAsync()).ShouldHaveSingleItem();
        var content = await client.ReadSkillResourceAsync(skill, skill.Uri);
#pragma warning restore MCPEXP005
        content.Contents.ShouldHaveSingleItem().ShouldBeOfType<TextResourceContents>().Text.ShouldContain("create_character");
    }

    /// <summary>Проверка scope не должна мешать SDK самому ответить на негодное тело.</summary>
    [Theory]
    [InlineData("не JSON", HttpStatusCode.BadRequest)]
    [InlineData("[]", HttpStatusCode.BadRequest)]
    // Пакеты SDK не поддерживает, поэтому обойти проверку, завернув вызов в массив, нельзя.
    [InlineData("""[{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"add_comment"}}]""", HttpStatusCode.BadRequest)]
    // Одиночный суррогат: JSON верный, но строку из него не прочитать.
    [InlineData("""{"jsonrpc":"2.0","id":1,"method":"\ud800"}""", HttpStatusCode.BadRequest)]
    // Ошибка здесь уже внутри JSON-RPC.
    [InlineData("""{"jsonrpc":"2.0","id":1,"method":"tools/call","params":null}""", HttpStatusCode.OK)]
    public async Task MalformedBody_IsLeftToSdk(string body, HttpStatusCode expected)
    {
        var response = await Post(
            factory.Tokens.Issue(masterId, ReadScope, projectId), new StringContent(body, new MediaTypeHeaderValue("application/json")));

        response.StatusCode.ShouldBe(expected);
    }

    private Dictionary<string, object?> AddCommentArguments() => new()
    {
        ["discussionId"] = discussionId.ToString(),
        ["text"] = "Второй",
        ["isVisibleToPlayer"] = false,
    };

    private Task<HttpResponseMessage> PostToolCall(string token, string toolName)
        => Post(token, JsonContent.Create(new
        {
            jsonrpc = "2.0",
            id = 7,
            method = "tools/call",
            @params = new { name = toolName, arguments = AddCommentArguments() },
        }));

    private async Task<HttpResponseMessage> Post(string token, HttpContent content)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/mcp") { Content = content };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Accept.ParseAdd("application/json, text/event-stream");
        return await factory.CreateClient().SendAsync(request);
    }

    private async Task<McpClient> Connect(string token)
    {
        var httpClient = factory.CreateClient();
        httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await McpClient.CreateAsync(new HttpClientTransport(
            new HttpClientTransportOptions { Endpoint = new Uri("http://localhost/mcp"), TransportMode = HttpTransportMode.StreamableHttp },
            httpClient,
            ownsHttpClient: true));
    }

    private async Task<string?[]> GetTexts(McpClient client)
    {
        var result = await client.CallToolAsync(
            "get_comments", new Dictionary<string, object?> { ["discussionId"] = discussionId.ToString() });
        result.IsError.ShouldNotBe(true, GetText(result));
        using var json = JsonDocument.Parse(GetText(result));
        return [.. json.RootElement.GetProperty("comments").EnumerateArray().Select(comment => comment.GetProperty("text").GetString())];
    }

    private static string GetText(CallToolResult result)
        => string.Concat(result.Content.OfType<TextContentBlock>().Select(block => block.Text));

    private sealed class FakeIdPortalApplicationFactory : McpEnabledApplicationFactory
    {
        public FakeIdPortalTokens Tokens => Services.GetRequiredService<FakeIdPortalTokens>();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);

            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton(sp => new FakeIdPortalTokens(
                    $"https://{sp.GetRequiredService<IOptions<JoinRpgHostNamesOptions>>().Value.MainHost}/mcp"));
                services.AddTransient<FakeIdPortalHandler>();
                services.ConfigureHttpClientDefaults(http => http.AddHttpMessageHandler<FakeIdPortalHandler>());
            });
        }
    }
}
