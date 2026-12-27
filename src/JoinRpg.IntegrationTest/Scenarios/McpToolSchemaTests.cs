using System.Reflection;
using System.Text.Json;
using JoinRpg.IntegrationTest.TestInfrastructure;
using JoinRpg.Mcp;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Server;

namespace JoinRpg.IntegrationTest.Scenarios;

/// <summary>
/// Схема инструментов, которую сервер публикует клиенту, — на живом хосте Portal с его
/// настоящим Autofac-контейнером и настоящей регистрацией MCP.
/// </summary>
/// <remarks>
/// Контейнер здесь принципиален. SDK исключает из схемы параметры, которые способен выдать
/// контейнер, а Autofac неявно разрешает массивы и интерфейсные коллекции как «все регистрации
/// элемента»: <c>GetService(typeof(int[]))</c> возвращает пустой массив. Из-за этого
/// <c>int[] characterIds</c> исчезал из схемы, клиент не мог его передать, а сервер получал
/// пустоту.
///
/// Прошлые версии этого теста строили схему сначала вовсе без контейнера, потом с пустым
/// Autofac, собранным в тесте. Оба варианта — подделка: в Portal зарегистрированы модули, и
/// параметр, разрешимый там, но не в пустом контейнере, снова прошёл бы незамеченным. Поэтому
/// схема берётся из того же <see cref="McpServerOptions"/>, который отдаёт живой хост.
/// </remarks>
public class McpToolSchemaTests(McpEnabledApplicationFactory factory) : IClassFixture<McpEnabledApplicationFactory>
{
    [Theory]
    [InlineData("list_characters", "projectId", "integer")]
    [InlineData("list_characters", "groupId", "integer")]
    [InlineData("get_characters", "projectId", "integer")]
    [InlineData("get_characters", "characterIds", "array")]
    [InlineData("search_characters", "projectId", "integer")]
    [InlineData("search_characters", "query", "string")]
    [InlineData("get_project_overview", "projectId", "integer")]
    [InlineData("get_masters", "projectId", "integer")]
    [InlineData("search_claims", "projectId", "integer")]
    [InlineData("get_claims", "projectId", "integer")]
    [InlineData("get_claims", "claimIds", "array")]
    [InlineData("get_comments", "projectId", "integer")]
    [InlineData("get_comments", "discussionId", "integer")]
    [InlineData("add_comment", "projectId", "integer")]
    [InlineData("add_comment", "discussionId", "integer")]
    [InlineData("add_comment", "text", "string")]
    // Без обязательности забытая видимость молча стала бы false или true.
    [InlineData("add_comment", "isVisibleToPlayer", "boolean")]
    [InlineData("create_character", "projectId", "integer")]
    [InlineData("create_character", "fields", "array")]
    [InlineData("search_plots", "projectId", "integer")]
    [InlineData("get_plots_for_target", "projectId", "integer")]
    [InlineData("search_plot_elements", "projectId", "integer")]
    [InlineData("get_plots", "projectId", "integer")]
    [InlineData("get_plots", "plotFolderIds", "array")]
    [InlineData("get_plot_elements", "projectId", "integer")]
    [InlineData("get_plot_elements", "elements", "array")]
    [InlineData("update_character_fields", "projectId", "integer")]
    [InlineData("update_character_fields", "characterId", "integer")]
    [InlineData("update_character_fields", "fields", "array")]
    public void Parameter_IsPublishedRequiredAndTyped(string toolName, string parameter, string expectedType)
    {
        var schema = SchemaOf(toolName);

        var properties = schema.GetProperty("properties");
        properties.TryGetProperty(parameter, out var property)
            .ShouldBeTrue($"параметра '{parameter}' нет в схеме {toolName} — клиент не сможет его передать");
        property.GetProperty("type").GetString().ShouldBe(expectedType);

        schema.GetProperty("required").EnumerateArray().Select(x => x.GetString())
            .ShouldContain(parameter, $"параметр '{parameter}' у {toolName} должен быть обязательным");
    }

    [Theory]
    [InlineData("get_characters", "characterIds")]
    [InlineData("get_claims", "claimIds")]
    [InlineData("get_plots", "plotFolderIds")]
    public void Ids_AreArrayOfIntegers(string toolName, string parameter)
    {
        // Массив id — единственный способ забрать несколько объектов одним вызовом, поэтому
        // проверяется и тип элементов.
        var items = SchemaOf(toolName)
            .GetProperty("properties").GetProperty(parameter).GetProperty("items");

        items.GetProperty("type").GetString().ShouldBe("integer");
    }

    [Theory]
    [InlineData("search_claims", "query")]
    [InlineData("search_claims", "status")]
    [InlineData("search_claims", "characterGroupId")]
    [InlineData("search_claims", "responsibleMasterUserId")]
    [InlineData("get_comments", "limit")]
    [InlineData("get_comments", "beforeCommentId")]
    [InlineData("add_comment", "parentCommentId")]
    [InlineData("create_character", "isHot")]
    [InlineData("create_character", "isAcceptingClaims")]
    [InlineData("create_character", "slotName")]
    [InlineData("create_character", "slotLimit")]
    [InlineData("search_plots", "query")]
    [InlineData("search_plots", "status")]
    [InlineData("search_plots", "afterPlotFolderId")]
    [InlineData("get_plots_for_target", "characterId")]
    [InlineData("get_plots_for_target", "characterGroupId")]
    [InlineData("get_plots_for_target", "afterPlotFolderId")]
    [InlineData("search_plot_elements", "query")]
    [InlineData("search_plot_elements", "mentionedCharacterId")]
    [InlineData("search_plot_elements", "afterPlotFolderId")]
    [InlineData("search_plot_elements", "afterPlotElementId")]
    public void OptionalParameters_ArePublishedAndNotRequired(string toolName, string parameter)
    {
        var schema = SchemaOf(toolName);

        schema.GetProperty("properties").TryGetProperty(parameter, out _)
            .ShouldBeTrue($"параметра '{parameter}' нет в схеме — клиент не сможет его передать");
        schema.GetProperty("required").EnumerateArray().Select(x => x.GetString()).ShouldNotContain(parameter);
    }

    /// <summary>Тип и видимость модель обязана выбрать сама, по именам: забытая видимость молча стала бы Public.</summary>
    [Theory]
    [InlineData("characterType", "Player", "NonPlayer", "Slot")]
    [InlineData("characterVisibility", "Public", "PlayerHidden", "Private")]
    public void CreateCharacter_EnumsAreRequiredStrings(string parameter, params string[] names)
    {
        var schema = SchemaOf("create_character");

        schema.GetProperty("properties").GetProperty(parameter).GetProperty("enum")
            .EnumerateArray().Select(x => x.GetString()).ShouldBe(names);
        schema.GetProperty("required").EnumerateArray().Select(x => x.GetString()).ShouldContain(parameter);
    }

    [Fact]
    public void CreateCharacter_FieldsAreIdAndValue()
    {
        var items = SchemaOf("create_character").GetProperty("properties").GetProperty("fields").GetProperty("items");

        items.GetProperty("properties").GetProperty("fieldId").GetProperty("type").GetString().ShouldBe("integer");
        items.GetProperty("properties").GetProperty("value").GetProperty("type").GetString().ShouldBe("string");
        items.GetProperty("required").EnumerateArray().Select(x => x.GetString()).ShouldBe(["fieldId", "value"], ignoreOrder: true);
    }

    /// <summary>Модель должна видеть имена групп статусов, а не числа.</summary>
    [Fact]
    public void SearchClaims_StatusIsStringEnum()
    {
        var status = SchemaOf("search_claims").GetProperty("properties").GetProperty("status");

        status.GetProperty("enum").EnumerateArray()
            .Where(x => x.ValueKind == JsonValueKind.String)
            .Select(x => x.GetString())
            .ShouldBe(["Any", "Active", "Discussion", "Approved", "OnHold", "Declined"]);
    }

    /// <summary>Номер версии у каждой вводной свой, поэтому элементы списка — объекты.</summary>
    [Fact]
    public void GetPlotElements_ItemsAreObjectsWithOptionalVersion()
    {
        var items = SchemaOf("get_plot_elements").GetProperty("properties").GetProperty("elements").GetProperty("items");

        items.GetProperty("properties").TryGetProperty("plotElementId", out _).ShouldBeTrue();
        items.GetProperty("properties").TryGetProperty("version", out _).ShouldBeTrue();
        items.GetProperty("required").EnumerateArray().Select(x => x.GetString()).ShouldBe(["plotFolderId", "plotElementId"], ignoreOrder: true);
    }

    /// <summary>
    /// Страж на саму причину, через <b>живой</b> контейнер Portal: если контейнер способен выдать
    /// тип параметра, SDK молча уберёт этот параметр из схемы, и клиент не сможет его передать.
    /// </summary>
    /// <remarks>
    /// Проверка идёт по сигнатурам методов, а не по схеме, поэтому ловит и инструмент без
    /// параметров, и новый инструмент с неудачным типом — не дожидаясь жалоб от клиента.
    /// Контейнер именно настоящий: в пустом контейнере, собранном в тесте, разрешались бы только
    /// коллекции, а зарегистрированные в Portal типы прошли бы незамеченными.
    /// </remarks>
    [Theory]
    [InlineData(typeof(CharacterMcpTools))]
    [InlineData(typeof(ClaimMcpTools))]
    [InlineData(typeof(CommentMcpTools))]
    [InlineData(typeof(PlotMcpTools))]
    [InlineData(typeof(ProjectMcpTools))]
    public void ToolParameterTypes_AreNotResolvableByLiveContainer(Type toolType)
    {
        var methods = toolType
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m => m.GetCustomAttributes(typeof(McpServerToolAttribute), inherit: false).Length > 0)
            .ToList();

        methods.ShouldNotBeEmpty($"у {toolType.Name} не нашлось методов с [McpServerTool]");

        using var scope = factory.Services.CreateScope();

        foreach (var method in methods)
        {
            foreach (var parameter in method.GetParameters())
            {
                scope.ServiceProvider.GetService(parameter.ParameterType).ShouldBeNull(
                    $"{toolType.Name}.{method.Name}: контейнер умеет выдать "
                    + $"{parameter.ParameterType.Name} для параметра '{parameter.Name}', "
                    + "значит SDK уберёт его из схемы и клиент не сможет его передать");
            }
        }
    }

    private JsonElement SchemaOf(string toolName)
    {
        var tool = PublishedTools().SingleOrDefault(t => t.ProtocolTool.Name == toolName)
            ?? throw new InvalidOperationException(
                $"Инструмент '{toolName}' не опубликован. Есть: "
                + string.Join(", ", PublishedTools().Select(t => t.ProtocolTool.Name)));

        return JsonSerializer.SerializeToElement(tool.ProtocolTool.InputSchema);
    }

    /// <summary>То, что живой хост реально отдаёт в tools/list.</summary>
    private IReadOnlyCollection<McpServerTool> PublishedTools()
    {
        var options = factory.Services.GetRequiredService<IOptions<McpServerOptions>>().Value;
        var tools = options.ToolCollection
            ?? throw new InvalidOperationException("MCP-инструменты не зарегистрированы на хосте");

        return [.. tools];
    }
}
