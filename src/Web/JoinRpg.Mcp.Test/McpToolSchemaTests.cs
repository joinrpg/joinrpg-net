using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Server;

namespace JoinRpg.Mcp.Test;

/// <summary>
/// Формат id виден модели в схеме каждого инструмента, а чисел на месте id нет нигде (ADR036 §3).
/// </summary>
/// <remarks>Что контейнер Portal не прячет параметры, проверяет одноимённый интеграционный тест.</remarks>
public class McpToolSchemaTests
{
    private static readonly Dictionary<string, JsonElement> Schemas = CreateTools()
        .ToDictionary(tool => tool.ProtocolTool.Name, tool => tool.ProtocolTool.InputSchema);

    public static TheoryData<string> ToolNames => [.. Schemas.Keys];

    [Fact]
    public void AllToolsAreChecked() => Schemas.Count.ShouldBe(McpToolAnnotationsTests.ToolMethods().Count());

    [Theory]
    [MemberData(nameof(ToolNames))]
    public void Ids_AreStringsWithPattern(string toolName)
    {
        foreach (var (name, schema) in Properties(Schemas[toolName]))
        {
            var isList = name.EndsWith("Ids", StringComparison.Ordinal);
            if (!isList && !name.EndsWith("Id", StringComparison.Ordinal))
            {
                continue;
            }

            var id = isList ? schema.GetProperty("items") : schema;
            Types(id).Where(type => type != "null").ShouldBe(["string"], $"{toolName}: {name}");
            id.TryGetProperty("pattern", out _).ShouldBeTrue($"{toolName}: у {name} нет pattern");
            id.GetProperty("description").GetString()!.ShouldContain("Например, ", Case.Sensitive, $"{toolName}: {name}");
        }
    }

    [Fact]
    public void FieldValue_NeedsOnlyFieldId()
    {
        var item = Schemas["update_character_fields"].GetProperty("properties").GetProperty("fields").GetProperty("items");

        item.GetProperty("properties").EnumerateObject().Select(property => property.Name)
            .ShouldBe(["fieldId", "value", "variantIds", "userIds"], ignoreOrder: true);
        item.GetProperty("required").EnumerateArray().Select(name => name.GetString()).ShouldBe(["fieldId"]);
    }

    /// <summary>Все свойства схемы вместе с вложенными.</summary>
    private static IEnumerable<(string Name, JsonElement Schema)> Properties(JsonElement schema)
    {
        if (schema.ValueKind != JsonValueKind.Object)
        {
            return [];
        }

        var own = schema.TryGetProperty("properties", out var properties)
            ? properties.EnumerateObject().SelectMany(property =>
                (IEnumerable<(string, JsonElement)>)[(property.Name, property.Value), .. Properties(property.Value)])
            : [];
        return schema.TryGetProperty("items", out var items) ? own.Concat(Properties(items)) : own;
    }

    private static IEnumerable<string?> Types(JsonElement schema) => schema.GetProperty("type") is { ValueKind: JsonValueKind.Array } types
        ? types.EnumerateArray().Select(type => type.GetString())
        : [schema.GetProperty("type").GetString()];

    private static IEnumerable<McpServerTool> CreateTools()
    {
        var services = new ServiceCollection();
        _ = services.AddMcpServer()
            .WithJoinTools<CharacterMcpTools>()
            .WithJoinTools<ClaimMcpTools>()
            .WithJoinTools<CommentMcpTools>()
            .WithJoinTools<LinkMcpTools>()
            .WithJoinTools<PlotMcpTools>()
            .WithJoinTools<ProjectMcpTools>();
        return services.BuildServiceProvider().GetServices<McpServerTool>();
    }
}
