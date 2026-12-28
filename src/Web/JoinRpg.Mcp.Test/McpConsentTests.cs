using System.Reflection;
using System.Text.Json;
using JoinRpg.DomainTypes.Interfaces;
using ModelContextProtocol;

namespace JoinRpg.Mcp.Test;

/// <summary>
/// Проект приходит внутри каждого id, и непроверенный id обошёл бы выбор проектов на экране согласия (ADR036 §5).
/// Поэтому проверяется каждый id каждого инструмента, а список случаев строится по сигнатурам: новый инструмент
/// или параметр попадает сюда сам.
/// </summary>
public class McpConsentTests
{
    /// <summary>Проект, на который дано согласие; он же — в примере id.</summary>
    private const string GrantedProject = "1";

    /// <summary>
    /// Без каких ещё id вызов отклонили бы раньше проверки доступа: сюжетам нужен персонаж или группа.
    /// </summary>
    private static readonly Dictionary<(string Method, string Parameter), string> Companions = new()
    {
        [(nameof(PlotMcpTools.GetPlotsForTarget), "afterPlotFolderId")] = "characterId",
    };

    /// <param name="Property">Свойство элемента, если параметр — список объектов.</param>
    private sealed record IdSlot(MethodInfo Method, ParameterInfo Parameter, PropertyInfo? Property);

    private static IEnumerable<IdSlot> Slots() => McpToolAnnotationsTests.ToolMethods()
        .SelectMany(method => method.GetParameters().SelectMany(parameter => SlotsOf(method, parameter)));

    private static IEnumerable<IdSlot> SlotsOf(MethodInfo method, ParameterInfo parameter)
    {
        var type = ItemType(parameter.ParameterType);
        return IsProjectId(type)
            ? [new IdSlot(method, parameter, null)]
            : type.GetProperties()
                .Where(property => type.Assembly == typeof(McpAuthContext).Assembly && IsProjectId(ItemType(property.PropertyType)))
                .Select(property => new IdSlot(method, parameter, property));
    }

    private static Type ItemType(Type type)
        => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>) ? type.GetGenericArguments()[0] : type;

    private static bool IsProjectId(Type type) => type.IsAssignableTo(typeof(IProjectEntityId));

    public static TheoryData<string, string, string?> Cases()
    {
        var data = new TheoryData<string, string, string?>();
        foreach (var slot in Slots())
        {
            data.Add(slot.Method.Name, slot.Parameter.Name!, slot.Property?.Name);
        }
        return data;
    }

    /// <summary>Чужой только один id, остальные — из разрешённого проекта: иначе отказ мог бы прийти из-за них.</summary>
    [Theory]
    [MemberData(nameof(Cases))]
    public async Task IdOutsideConsent_IsRefusedBeforeReadingData(string methodName, string parameterName, string? propertyName)
    {
        var slot = Slots().Single(s => (s.Method.Name, s.Parameter.Name, s.Property?.Name) == (methodName, parameterName, propertyName));

        var error = await Should.ThrowAsync<McpException>(() => Invoke(slot));

        error.Message.ShouldContain("Доступ к проекту Project(2) не предоставлен");
    }

    /// <summary>
    /// Инструмент без единого id получал бы проект в обход проверки. У <c>get_links</c> id разных типов идут
    /// строками, и согласие для них проверяет <see cref="LinkMcpToolsTests"/>.
    /// </summary>
    [Fact]
    public void EveryToolExceptProjectListAndLinks_TakesProjectId()
        => McpToolAnnotationsTests.ToolMethods().Except(Slots().Select(slot => slot.Method)).Select(method => method.Name)
            .ShouldBe([nameof(LinkMcpTools.GetLinks), nameof(ProjectMcpTools.ListProjects)], ignoreOrder: true);

    private static async Task Invoke(IdSlot slot)
    {
        var toolType = slot.Method.DeclaringType!;
        var tools = toolType.GetConstructors().Single().Invoke([.. toolType.GetConstructors().Single().GetParameters()
            .Select(parameter => parameter.ParameterType == typeof(McpAuthContext)
                ? McpPersonalDataTests.CreateAuthContext(GrantedProject, string.Join(' ', McpScopes.Advertised))
                : CreateUntouchable(parameter.ParameterType))]);

        var companion = Companions.GetValueOrDefault((slot.Method.Name, slot.Parameter.Name!));
        object?[] arguments = [.. slot.Method.GetParameters().Select(parameter =>
            parameter == slot.Parameter ? CreateValue(parameter.ParameterType, slot.Property, foreign: true)
            : parameter.HasDefaultValue && parameter.Name != companion ? parameter.DefaultValue
            : CreateValue(parameter.ParameterType, foreignProperty: null, foreign: false))];

        await (Task)slot.Method.Invoke(tools, BindingFlags.DoNotWrapExceptions, null, arguments, null)!;
    }

    /// <summary>
    /// Чужой id — в самом параметре или, если он из объектов, в <paramref name="foreignProperty"/>. Из остальных
    /// свойств заполняются только обязательные.
    /// </summary>
    private static object CreateValue(Type type, PropertyInfo? foreignProperty, bool foreign)
    {
        var item = ItemType(type);
        object json = IsProjectId(item) ? CreateId(item, foreign)
            : item == typeof(string) ? "слово"
            : item.IsValueType ? Activator.CreateInstance(item)!
            : item.GetProperties()
                .Where(property => IsProjectId(ItemType(property.PropertyType)))
                .Where(property => property == foreignProperty || !IsList(property.PropertyType))
                .ToDictionary(
                    property => JsonNamingPolicy.CamelCase.ConvertName(property.Name),
                    property => IsList(property.PropertyType)
                        ? (object)new[] { CreateId(ItemType(property.PropertyType), foreign: true) }
                        : CreateId(property.PropertyType, property == foreignProperty));

        // Через JSON, как от клиента: так не нужно знать конструкторы.
        var element = JsonSerializer.SerializeToElement(IsList(type) ? new[] { json } : json, McpToolRegistration.SerializerOptions);
        return element.Deserialize(type, McpToolRegistration.SerializerOptions)!;
    }

    private static bool IsList(Type type) => ItemType(type) != type;

    private static string CreateId(Type type, bool foreign)
    {
        var example = McpEntityIdFormat.GetExample(type);
        return foreign ? example.Replace($"({GrantedProject}", "(2", StringComparison.Ordinal) : example;
    }

    private static object CreateUntouchable(Type service)
        => typeof(DispatchProxy).GetMethods().Single(method => method.Name == nameof(DispatchProxy.Create) && method.IsGenericMethod)
            .MakeGenericMethod(service, typeof(Untouchable))
            .Invoke(null, null)!;

    /// <summary>Любое обращение к данным до отказа роняет тест.</summary>
    public class Untouchable : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
            => throw new InvalidOperationException($"{targetMethod?.Name} вызван до проверки согласия");
    }
}
