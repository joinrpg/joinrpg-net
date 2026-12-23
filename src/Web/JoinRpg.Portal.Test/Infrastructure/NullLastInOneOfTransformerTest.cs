using JoinRpg.Portal.Infrastructure.XApi;
using Microsoft.OpenApi;

namespace JoinRpg.Portal.Test.Infrastructure;

public class NullLastInOneOfTransformerTest
{
    [Fact]
    public void NullablePropertyReference_NullMovedLast()
    {
        var document = new OpenApiDocument { Components = new OpenApiComponents() };
        var player = new OpenApiSchema { Type = JsonSchemaType.Object };
        var nullVariant = new OpenApiSchema { Type = JsonSchemaType.Null };
        var playerRef = new OpenApiSchemaReference("CharacterPlayerInfo", document);
        var property = new OpenApiSchema { OneOf = [nullVariant, playerRef] };
        document.Components.Schemas = new Dictionary<string, IOpenApiSchema>
        {
            ["CharacterPlayerInfo"] = player,
            ["CharacterInfo"] = new OpenApiSchema
            {
                Type = JsonSchemaType.Object,
                Properties = new Dictionary<string, IOpenApiSchema> { ["playerInfo"] = property },
            },
        };

        NullLastInOneOfTransformer.Apply(document);

        property.OneOf.ShouldBe([playerRef, nullVariant]);
    }

    [Fact]
    public void SelfReferencingSchemaWithAnyOf_NullMovedLastWithoutLooping()
    {
        var nullVariant = new OpenApiSchema { Type = JsonSchemaType.Null };
        var stringVariant = new OpenApiSchema { Type = JsonSchemaType.String };
        var node = new OpenApiSchema
        {
            Type = JsonSchemaType.Object,
            AnyOf = [nullVariant, stringVariant],
            Properties = new Dictionary<string, IOpenApiSchema>(),
        };
        node.Properties["self"] = node;
        var document = new OpenApiDocument
        {
            Components = new OpenApiComponents { Schemas = new Dictionary<string, IOpenApiSchema> { ["Node"] = node } },
        };

        NullLastInOneOfTransformer.Apply(document);

        node.AnyOf.ShouldBe([stringVariant, nullVariant]);
    }

    [Fact]
    public void NullableResponse_NullMovedLast()
    {
        var nullVariant = new OpenApiSchema { Type = JsonSchemaType.Null };
        var objectVariant = new OpenApiSchema { Type = JsonSchemaType.Object };
        var responseSchema = new OpenApiSchema { OneOf = [nullVariant, objectVariant] };
        var document = new OpenApiDocument
        {
            Paths = new OpenApiPaths
            {
                ["/x-game-api/1/characters/1"] = new OpenApiPathItem
                {
                    Operations = new Dictionary<HttpMethod, OpenApiOperation>
                    {
                        [HttpMethod.Get] = new OpenApiOperation
                        {
                            Responses = new OpenApiResponses
                            {
                                ["200"] = new OpenApiResponse
                                {
                                    Content = new Dictionary<string, IOpenApiMediaType>
                                    {
                                        ["application/json"] = new OpenApiMediaType { Schema = responseSchema },
                                    },
                                },
                            },
                        },
                    },
                },
            },
        };

        NullLastInOneOfTransformer.Apply(document);

        responseSchema.OneOf.ShouldBe([objectVariant, nullVariant]);
    }
}
