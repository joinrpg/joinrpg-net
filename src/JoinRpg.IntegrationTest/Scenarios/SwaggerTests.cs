using System.Text.Json;
using JoinRpg.IntegrationTest.TestInfrastructure;

namespace JoinRpg.IntegrationTest.Scenarios;

public class SwaggerTests(JoinApplicationFactory factory) : IClassFixture<JoinApplicationFactory>
{
    [Fact]
    public async Task SwaggerShouldWork()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/openapi/v1.json");

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync();
            Assert.Fail(
                $"Expected success from /openapi/v1.json but got {(int)response.StatusCode}.\n" +
                $"Response body:\n{body}");
        }
    }

    /// <summary>
    /// ИИ-агент читает страницу без JS: адрес схемы должен быть и в HTML, и в swagger-initializer.js,
    /// где в дистрибутиве Swagger UI стоит демонстрационный petstore.
    /// </summary>
    [Theory]
    [InlineData("/swagger/index.html")]
    [InlineData("/swagger/swagger-initializer.js")]
    public async Task SwaggerUi_WithoutJs_PointsToOurSchema(string path)
    {
        var content = await factory.CreateClient().GetStringAsync(path);

        content.ShouldContain("/openapi/v1.json");
        content.ShouldNotContain("petstore");
    }

    /// <summary>
    /// Теги без единой операции Swagger UI показывает пустыми разделами — так в документ
    /// просачивались контроллеры внутреннего API сайта (<c>/webapi</c>).
    /// </summary>
    [Fact]
    public async Task DocumentShouldContainOnlyExternalApi()
    {
        var client = factory.CreateClient();

        using var document = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json"));

        var paths = document.RootElement.GetProperty("paths").EnumerateObject().ToList();
        paths.ShouldNotBeEmpty();
        paths.ShouldAllBe(p => p.Name.StartsWith("/x-api/") || p.Name.StartsWith("/x-game-api/"));

        var usedTags = paths
            .SelectMany(p => p.Value.EnumerateObject())
            .Where(operation => operation.Value.ValueKind == JsonValueKind.Object)
            .SelectMany(operation => operation.Value.GetProperty("tags").EnumerateArray())
            .Select(tag => tag.GetString())
            .Distinct();
        var declaredTags = document.RootElement
            .GetProperty("tags")
            .EnumerateArray()
            .Select(tag => tag.GetProperty("name").GetString());
        declaredTags.ShouldBe(usedTags, ignoreOrder: true);

        // Схема только из внутреннего API (ExpensesController)
        document.RootElement
            .GetProperty("components")
            .GetProperty("schemas")
            .TryGetProperty("BudgetItemViewModel", out _)
            .ShouldBeFalse();
    }

    /// <summary>
    /// Swagger UI не умеет <c>type: ["integer", "string"]</c> и считает такой параметр незаполненным.
    /// </summary>
    [Fact]
    public async Task IntegerRouteParameterShouldBePlainInteger()
    {
        var client = factory.CreateClient();

        using var document = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json"));

        var parameter = document.RootElement
            .GetProperty("paths")
            .GetProperty("/x-game-api/{projectId}/schedule/all")
            .GetProperty("get")
            .GetProperty("parameters")
            .EnumerateArray()
            .Single(p => p.GetProperty("name").GetString() == "projectId");
        var schema = parameter.GetProperty("schema");

        schema.GetProperty("type").ValueKind.ShouldBe(JsonValueKind.String);
        schema.GetProperty("type").GetString().ShouldBe("integer");
        schema.TryGetProperty("pattern", out _).ShouldBeFalse();
    }

    /// <summary>
    /// Swagger UI строит пример по первому варианту <c>oneOf</c>: если первым стоит <c>null</c>,
    /// вместо объекта с полями в Example Value показывается <c>null</c>.
    /// </summary>
    [Fact]
    public async Task NullableObjectPropertyShouldListReferenceBeforeNull()
    {
        var client = factory.CreateClient();

        using var document = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json"));

        var variants = document.RootElement
            .GetProperty("components")
            .GetProperty("schemas")
            .GetProperty("CharacterInfo")
            .GetProperty("properties")
            .GetProperty("playerInfo")
            .GetProperty("oneOf")
            .EnumerateArray()
            .ToList();

        variants.Count.ShouldBe(2);
        variants[0].GetProperty("$ref").GetString().ShouldBe("#/components/schemas/CharacterPlayerInfo");
        variants[1].GetProperty("type").GetString().ShouldBe("null");
    }

    /// <summary>
    /// Enum'ы передаются числами: без перечисления значений клиент не знает, какое число что значит (#6517).
    /// </summary>
    [Fact]
    public async Task EnumSchemaShouldListNumbersWithNames()
    {
        var client = factory.CreateClient();

        using var document = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json"));

        var schema = document.RootElement
            .GetProperty("components").GetProperty("schemas").GetProperty("CharacterTypeApi");

        schema.GetProperty("type").GetString().ShouldBe("integer");
        schema.GetProperty("enum").EnumerateArray().Select(x => x.GetInt32()).ShouldBe([0, 1, 2]);
        schema.GetProperty("x-enum-varnames").EnumerateArray().Select(x => x.GetString())
            .ShouldBe(["Player", "NonPlayer", "Slot"]);
        schema.GetProperty("description").GetString().ShouldNotBeNull().ShouldContain("1 = NonPlayer");
    }

    /// <summary>
    /// Правила значений нужны в обоих методах, которые пишут поля персонажа (#6517).
    /// </summary>
    [Fact]
    public async Task FieldValuesSchemaShouldDescribeValuesByFieldType()
    {
        var client = factory.CreateClient();

        using var document = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json"));
        var root = document.RootElement;

        var onCreate = root
            .GetProperty("components").GetProperty("schemas").GetProperty("CreateCharacterRequest")
            .GetProperty("properties").GetProperty("fieldValues");
        var onUpdate = root
            .GetProperty("paths").GetProperty("/x-game-api/{projectId}/characters/{characterId}/fields").GetProperty("post")
            .GetProperty("requestBody").GetProperty("content").GetProperty("application/json").GetProperty("schema");

        foreach (var schema in new[] { onCreate, onUpdate })
        {
            var description = schema.GetProperty("description").GetString().ShouldNotBeNull();
            // Новый тип поля без правила в описании: допиши его в FieldValuesSchemaTransformer.
            foreach (var fieldType in Enum.GetNames<ProjectFieldType>())
            {
                description.ShouldContain($"`{fieldType}`");
            }
            schema.GetProperty("additionalProperties").GetProperty("anyOf").GetArrayLength().ShouldBeGreaterThan(1);
        }
    }
}
