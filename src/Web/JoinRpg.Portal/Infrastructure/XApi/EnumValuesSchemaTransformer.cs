using System.Globalization;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace JoinRpg.Portal.Infrastructure.XApi;

/// <summary>
/// Enum'ы в x-api передаются числами, и генератор описывает их просто как <c>type: integer</c>: какое число что
/// значит, из схемы не узнать (#6517). Перечисляем допустимые числа, а их имена — в <c>x-enum-varnames</c>
/// (его понимают генераторы клиентов) и в описании (его видит человек в Swagger UI).
/// </summary>
/// <remarks>
/// Сам формат JSON не меняется: переход на строки сломал бы существующих клиентов.
/// </remarks>
public sealed class EnumValuesSchemaTransformer : IOpenApiSchemaTransformer
{
    public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        var type = context.JsonTypeInfo.Type;
        if ((Nullable.GetUnderlyingType(type) ?? type) is { IsEnum: true } enumType)
        {
            Describe(schema, enumType);
        }
        return Task.CompletedTask;
    }

    public static void Describe(OpenApiSchema schema, Type enumType)
    {
        // Enum, который сериализуется строкой, генератор описывает сам.
        if (schema.Type is not { } schemaType || !schemaType.HasFlag(JsonSchemaType.Integer))
        {
            return;
        }

        var values = Enum.GetNames(enumType)
            .Select(name => (Name: name, Value: Convert.ToInt64(Enum.Parse(enumType, name), CultureInfo.InvariantCulture)))
            .ToList();

        schema.Enum = [.. values.Select(value => (JsonNode)JsonValue.Create(value.Value))];

        schema.Extensions ??= new Dictionary<string, IOpenApiExtension>();
        schema.Extensions["x-enum-varnames"] = new JsonNodeExtension(
            new JsonArray([.. values.Select(value => (JsonNode?)JsonValue.Create(value.Name))]));

        var legend = string.Join(", ", values.Select(value => $"{value.Value} = {value.Name}"));
        schema.Description = string.IsNullOrWhiteSpace(schema.Description) ? legend : $"{schema.Description.Trim()}\n\n{legend}";
    }
}
