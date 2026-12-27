using System.ComponentModel;
using System.IO.Pipelines;
using System.Text.Json;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Forums;
using JoinRpg.DomainTypes.Interfaces;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.DomainTypes.ProjectMetadata;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace JoinRpg.Mcp.Test;

/// <summary>
/// Типизированные id в MCP (ADR036): формат, схема и ошибки — через настоящие сервер и клиент SDK, потому что
/// половина поведения (что клиент увидит в схеме и в тексте ошибки) зависит от него.
/// </summary>
public class McpEntityIdTests
{
    /// <summary>Строки запоминают чаты и промпты пользователей: менять формат нельзя.</summary>
    public static TheoryData<object, string> PublishedFormats => new()
    {
        { new ProjectIdentification(1), "Project(1)" },
        { new CharacterIdentification(1, 2), "CharacterId(1-2)" },
        { new CharacterGroupIdentification(1, 2), "CharacterGroupId(1-2)" },
        { new ClaimIdentification(1, 2), "ClaimId(1-2)" },
        { new ProjectFieldIdentification(1, 2), "ProjectFieldId(1-2)" },
        { new ProjectFieldVariantIdentification(1, 2, 3), "ProjectFieldVariantId(1-2-3)" },
        { new PlotFolderIdentification(1, 2), "PlotFolderId(1-2)" },
        { new PlotElementIdentification(1, 2, 3), "PlotElementId(1-2-3)" },
        { new ProjectRolesListIdentification(1, 2), "ProjectRolesListId(1-2)" },
        { new ForumThreadIdentification(1, 2), "ForumThreadId(1-2)" },
        { new ProjectDiscussionIdentification(1, 2), "ProjectDiscussionId(1-2)" },
        { new ProjectCommentIdentification(1, 2), "ProjectCommentId(1-2)" },
        { new UserIdentification(1), "UserId(1)" },
    };

    [Theory]
    [MemberData(nameof(PublishedFormats))]
    public void Format_IsStableAndRoundTrips(object id, string expected)
    {
        var options = McpToolRegistration.SerializerOptions;

        JsonSerializer.SerializeToElement(id, id.GetType(), options).GetString().ShouldBe(expected);
        JsonSerializer.Deserialize($"\"{expected}\"", id.GetType(), options).ShouldBe(id);
        McpEntityIdFormat.GetExample(id.GetType()).ShouldBe(expected);
    }

    /// <summary>Пример в схеме и в ошибке собирается из шаблона генератора — он обязан разбираться.</summary>
    [Fact]
    public void Example_IsValidForEveryProjectEntityId()
    {
        var types = typeof(IProjectEntityId).Assembly.GetExportedTypes()
            .Where(type => type.IsAssignableTo(typeof(IProjectEntityId)) && !type.IsInterface)
            .ToList();

        types.ShouldNotBeEmpty();
        foreach (var type in types)
        {
            var example = McpEntityIdFormat.GetExample(type);
            JsonSerializer.Deserialize($"\"{example}\"", type, McpToolRegistration.SerializerOptions)!.ToString().ShouldBe(example);
        }
    }

    [Theory]
    [InlineData("ClaimId(1-2)")]
    [InlineData(null)]
    public async Task ValidId_ReachesTool(string? optional)
    {
        await using var connection = await TestConnection.OpenAsync();
        var client = connection.Client;

        var result = await client.CallToolAsync("one", new Dictionary<string, object?> { ["claimId"] = "ClaimId(1-5)", ["other"] = optional });

        result.IsError.ShouldNotBe(true, TextOf(result));
        TextOf(result).ShouldContain("ClaimId(1-5)");
    }

    /// <summary>Модель должна узнать, что исправить: общий текст SDK ей не поможет.</summary>
    [Theory]
    [InlineData(5)]
    [InlineData("5")]
    [InlineData("1-5")]
    [InlineData("Claim(1-5)")]
    [InlineData("CharacterId(1-5)")]
    [InlineData(" ClaimId(1-5)")]
    public async Task InvalidId_IsRefusedWithExplanation(object value)
    {
        await using var connection = await TestConnection.OpenAsync();
        var client = connection.Client;

        var single = await client.CallToolAsync("one", new Dictionary<string, object?> { ["claimId"] = value });
        var list = await client.CallToolAsync("many", new Dictionary<string, object?> { ["claimIds"] = new[] { "ClaimId(1-1)", value } });

        foreach (var result in new[] { single, list })
        {
            result.IsError.ShouldBe(true);
            TextOf(result).ShouldContain("Ожидается id вида ClaimId(1-2)");
            TextOf(result).ShouldContain(value.ToString()!);
        }
    }

    [Fact]
    public async Task Schema_DescribesIds()
    {
        await using var connection = await TestConnection.OpenAsync();
        var tools = await connection.Client.ListToolsAsync();

        var one = Properties(tools, "one");
        AssertId(one.GetProperty("claimId"));
        one.GetProperty("claimId").GetProperty("type").GetString().ShouldBe("string");
        one.GetProperty("claimId").GetProperty("description").GetString().ShouldBe("Id заявки. Например, ClaimId(1-2).");
        AssertId(one.GetProperty("other"));
        one.GetProperty("other").GetProperty("type").EnumerateArray().Select(x => x.GetString()).ShouldBe(["string", "null"]);

        AssertId(Properties(tools, "many").GetProperty("claimIds").GetProperty("items"));

        var item = Properties(tools, "nested").GetProperty("items").GetProperty("items").GetProperty("properties");
        AssertId(item.GetProperty("claimId"));
        item.GetProperty("number").TryGetProperty("pattern", out _).ShouldBeFalse();
    }

    private static void AssertId(JsonElement schema)
    {
        schema.GetProperty("pattern").GetString().ShouldBe(ClaimIdentification.ExactPattern);
        schema.GetProperty("description").GetString()!.ShouldEndWith("Например, ClaimId(1-2).");
    }

    private static JsonElement Properties(IList<McpClientTool> tools, string name)
        => tools.Single(tool => tool.Name == name).JsonSchema.GetProperty("properties");

    private static string TextOf(CallToolResult result)
        => string.Concat(result.Content.OfType<TextContentBlock>().Select(block => block.Text));

    /// <summary>Сервер и клиент SDK, соединённые в памяти.</summary>
    private sealed class TestConnection(ServiceProvider services, Pipe toServer, Task serverTask, McpClient client) : IAsyncDisposable
    {
        public McpClient Client => client;

        public static async Task<TestConnection> OpenAsync()
        {
            Pipe toServer = new(), toClient = new();
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddMcpServer()
                .WithStreamServerTransport(toServer.Reader.AsStream(), toClient.Writer.AsStream())
                .WithJoinTools<SampleTools>();

            var provider = services.BuildServiceProvider();
            var serverTask = provider.GetRequiredService<McpServer>().RunAsync();
            var client = await McpClient.CreateAsync(
                new StreamClientTransport(toServer.Writer.AsStream(), toClient.Reader.AsStream()));

            return new TestConnection(provider, toServer, serverTask, client);
        }

        public async ValueTask DisposeAsync()
        {
            await client.DisposeAsync();

            // Клиент поток не закрывает, а сервер работает, пока тот не кончится.
            await toServer.Writer.CompleteAsync();
            await serverTask.WaitAsync(TimeSpan.FromSeconds(10));
            await services.DisposeAsync();
        }
    }

    [McpServerToolType]
    internal sealed class SampleTools
    {
        [McpServerTool(Name = "one")]
        public ClaimIdentification One([Description("Id заявки")] ClaimIdentification claimId, ClaimIdentification? other = null)
            => claimId;

        [McpServerTool(Name = "many")]
        public int Many(List<ClaimIdentification> claimIds) => claimIds.Count;

        [McpServerTool(Name = "nested")]
        public int Nested(List<SampleItem> items) => items.Count;
    }

    internal sealed class SampleItem
    {
        public required ClaimIdentification ClaimId { get; init; }

        public int? Number { get; init; }
    }
}
