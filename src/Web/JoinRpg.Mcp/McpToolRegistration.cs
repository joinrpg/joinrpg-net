using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace JoinRpg.Mcp;

/// <summary>
/// Регистрация инструментов с типизированными id (ADR036). Замена <c>WithTools&lt;T&gt;</c> из SDK: тот не
/// позволяет дополнить схему, а без этого модель не узнает формат id.
/// </summary>
/// <remarks>
/// TODO (#6856): вернуться к <c>WithTools&lt;T&gt;</c>, когда он научится принимать <c>SchemaCreateOptions</c>:
/// https://github.com/modelcontextprotocol/csharp-sdk/issues/1865.
/// </remarks>
internal static class McpToolRegistration
{
    /// <summary>Настройки SDK и строгий разбор id.</summary>
    internal static JsonSerializerOptions SerializerOptions { get; } = new(McpJsonUtilities.DefaultOptions)
    {
        Converters = { new McpEntityIdConverterFactory() },
    };

    /// <summary>То же, но пустые поля в ответ не попадают. SDK по умолчанию пишет <c>null</c> явно.</summary>
    internal static JsonSerializerOptions WithoutNullsSerializerOptions { get; } = new(SerializerOptions)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private static AIJsonSchemaCreateOptions SchemaOptions { get; } = new() { TransformSchemaNode = DescribeIds };

    public static IMcpServerBuilder WithJoinTools<TTools>(this IMcpServerBuilder builder, JsonSerializerOptions? serializerOptions = null)
        where TTools : class
    {
        var methods = typeof(TTools)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(method => method.GetCustomAttribute<McpServerToolAttribute>() is not null);

        foreach (var method in methods)
        {
            _ = builder.Services.AddSingleton(services => McpServerTool.Create(
                method,
                request => ActivatorUtilities.CreateInstance<TTools>(
                    request.Services ?? throw new InvalidOperationException("У запроса MCP нет контейнера")),
                new McpServerToolCreateOptions
                {
                    // По контейнеру SDK решает, какие параметры придут из него, а какие — от клиента.
                    Services = services,
                    SerializerOptions = serializerOptions ?? SerializerOptions,
                    SchemaCreateOptions = SchemaOptions,
                }));
        }

        return builder;
    }

    private static JsonNode DescribeIds(AIJsonSchemaCreateContext context, JsonNode node)
    {
        var type = context.TypeInfo.Type;
        if (McpEntityIdFormat.IsEntityId(type))
        {
            // О типе со своим конвертером генератор схемы ничего не знает и пишет true — «что угодно».
            var schema = node as JsonObject ?? [];
            var isNullable = schema.ContainsKey("default") || context.PropertyInfo?.IsSetNullable == true;
            schema["type"] = isNullable ? new JsonArray("string", "null") : "string";
            AddFormat(schema, type);
            return schema;
        }

        // Для элементов списка преобразование отдельно не вызывается.
        if (context.TypeInfo.ElementType is { } elementType && McpEntityIdFormat.IsEntityId(elementType) && node is JsonObject list)
        {
            var items = new JsonObject { ["type"] = "string" };
            AddFormat(items, elementType);
            list["items"] = items;
        }

        return node;
    }

    private static void AddFormat(JsonObject schema, Type idType)
    {
        schema["pattern"] = McpEntityIdFormat.GetPattern(idType);

        // Пример — в описании, а не в examples: описание модели показывает любой клиент.
        var example = $"Например, {McpEntityIdFormat.GetExample(idType)}.";
        schema["description"] = schema["description"]?.GetValue<string>() is { Length: > 0 } description
            ? $"{description.TrimEnd().TrimEnd('.')}. {example}"
            : example;
    }
}
