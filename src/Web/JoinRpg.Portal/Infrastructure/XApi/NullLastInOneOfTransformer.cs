using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace JoinRpg.Portal.Infrastructure.XApi;

/// <summary>
/// Начиная с .NET 10 генератор описывает nullable-свойство со ссылкой на объект в терминах OpenAPI 3.1 как
/// <c>oneOf: [{ type: "null" }, { $ref: ... }]</c> — вариант <c>null</c> идёт первым. Swagger UI строит
/// Example Value по первому варианту, поэтому вместо объекта с полями показывает просто <c>null</c>
/// (например, <c>CharacterInfo.playerInfo</c>), хотя схема объекта полная. Переносим <c>null</c> в конец
/// <c>oneOf</c>/<c>anyOf</c> — смысл схемы от порядка вариантов не меняется.
/// Это частный случай того, что Swagger UI в целом плохо поддерживает <c>null</c> из OpenAPI 3.1,
/// см. https://github.com/swagger-api/swagger-ui/issues/9056. Отдельного issue про пример из <c>oneOf</c>
/// нет, поэтому критерий удаления — поведение: убрать, когда Swagger UI начнёт строить пример
/// по первому не-<c>null</c> варианту (интеграционный тест в <c>SwaggerTests</c> тогда можно оставить).
/// </summary>
/// <remarks>
/// Трансформер документа, а не схемы: обёртка <c>oneOf</c> с <c>null</c> появляется уже при сборке документа,
/// поэтому обходим готовый документ целиком. Обходятся только места, где Microsoft.AspNetCore.OpenApi
/// реально генерирует схемы: компоненты-схемы, параметры, тела запросов и ответов операций.
/// </remarks>
public sealed class NullLastInOneOfTransformer : IOpenApiDocumentTransformer
{
    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        Apply(document);
        return Task.CompletedTask;
    }

    public static void Apply(OpenApiDocument document)
    {
        var visited = new HashSet<OpenApiSchema>(ReferenceEqualityComparer.Instance);

        foreach (var schema in document.Components?.Schemas?.Values ?? [])
        {
            Visit(schema, visited);
        }

        foreach (var pathItem in document.Paths?.Values ?? Enumerable.Empty<IOpenApiPathItem>())
        {
            foreach (var operation in pathItem.Operations?.Values ?? Enumerable.Empty<OpenApiOperation>())
            {
                foreach (var parameter in operation.Parameters ?? [])
                {
                    Visit(parameter.Schema, visited);
                }

                VisitContent(operation.RequestBody?.Content, visited);

                foreach (var response in operation.Responses?.Values ?? Enumerable.Empty<IOpenApiResponse>())
                {
                    VisitContent(response.Content, visited);
                }
            }
        }
    }

    private static void VisitContent(IDictionary<string, IOpenApiMediaType>? content, HashSet<OpenApiSchema> visited)
    {
        foreach (var mediaType in content?.Values ?? [])
        {
            Visit(mediaType.Schema, visited);
        }
    }

    private static void Visit(IOpenApiSchema? schema, HashSet<OpenApiSchema> visited)
    {
        // Ссылки ($ref) не раскрываем: целевые схемы обходятся из Components.
        if (schema is not OpenApiSchema concrete || !visited.Add(concrete))
        {
            return;
        }

        MoveNullLast(concrete.OneOf);
        MoveNullLast(concrete.AnyOf);

        foreach (var child in concrete.OneOf ?? [])
        {
            Visit(child, visited);
        }
        foreach (var child in concrete.AnyOf ?? [])
        {
            Visit(child, visited);
        }
        foreach (var child in concrete.AllOf ?? [])
        {
            Visit(child, visited);
        }
        foreach (var child in concrete.Properties?.Values ?? [])
        {
            Visit(child, visited);
        }
        Visit(concrete.Items, visited);
        Visit(concrete.AdditionalProperties, visited);
    }

    private static void MoveNullLast(IList<IOpenApiSchema>? variants)
    {
        if (variants is null)
        {
            return;
        }

        var nulls = variants.Where(IsNullOnly).ToList();
        foreach (var item in nulls)
        {
            _ = variants.Remove(item);
            variants.Add(item);
        }
    }

    private static bool IsNullOnly(IOpenApiSchema schema) => schema is OpenApiSchema { Type: JsonSchemaType.Null };
}
