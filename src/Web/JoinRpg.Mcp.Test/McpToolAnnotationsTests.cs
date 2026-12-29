using System.Reflection;
using ModelContextProtocol.Server;

namespace JoinRpg.Mcp.Test;

/// <summary>
/// Без явных пометок клиент обязан предполагать худшее (инструмент меняет и удаляет данные,
/// ходит во внешний мир), а каталог ChatGPT не примет сервер (#6719).
/// </summary>
public class McpToolAnnotationsTests
{
    public static TheoryData<string, string> Tools
    {
        get
        {
            var data = new TheoryData<string, string>();
            foreach (var method in ToolMethods())
            {
                data.Add(method.DeclaringType!.Name, method.Name);
            }
            return data;
        }
    }

    /// <summary>
    /// Конкретные значения не проверяются: у инструмента на запись они будут другими, и выбирать
    /// их надо осознанно.
    /// </summary>
    [Theory]
    [MemberData(nameof(Tools))]
    public void Tool_SetsAllHintsExplicitly(string typeName, string methodName)
    {
        var method = ToolMethods().Single(m => m.DeclaringType!.Name == typeName && m.Name == methodName);

        // Смотрим на то, что SDK публикует в tools/list: геттеры самого атрибута вместо
        // незаданного значения возвращают значение по умолчанию.
        var tool = McpServerTool.Create(method, _ => throw new NotSupportedException("Инструмент не вызывается"));

        var annotations = tool.ProtocolTool.Annotations.ShouldNotBeNull();
        annotations.ReadOnlyHint.ShouldNotBeNull("задай ReadOnly в [McpServerTool]");
        annotations.DestructiveHint.ShouldNotBeNull("задай Destructive в [McpServerTool]");
        annotations.OpenWorldHint.ShouldNotBeNull("задай OpenWorld в [McpServerTool]");
    }

    /// <summary>
    /// Пишущий инструмент без scope был бы доступен по согласию на чтение, а читающий с ним потребовал бы
    /// согласия заново. Объявлять scope надо, иначе клиент не узнает, что его можно запросить.
    /// </summary>
    [Theory]
    [MemberData(nameof(Tools))]
    public void Tool_RequiresAdvertisedScope_ExactlyWhenItWrites(string typeName, string methodName)
    {
        var method = ToolMethods().Single(m => m.DeclaringType!.Name == typeName && m.Name == methodName);
        var isReadOnly = method.GetCustomAttribute<McpServerToolAttribute>()!.ReadOnly;
        var scope = method.GetCustomAttribute<McpRequiredScopeAttribute>()?.Scope;

        if (isReadOnly)
        {
            scope.ShouldBeNull();
        }
        else
        {
            McpScopes.Advertised.ShouldContain(scope.ShouldNotBeNull());
        }
    }

    /// <summary>Без описания для человека страница /mcp/tools упадёт целиком.</summary>
    [Theory]
    [MemberData(nameof(Tools))]
    public void Tool_HasHumanDescription(string typeName, string methodName)
    {
        var method = ToolMethods().Single(m => m.DeclaringType!.Name == typeName && m.Name == methodName);

        method.GetCustomAttribute<McpHumanDescriptionAttribute>()
            .ShouldNotBeNull("добавь [McpHumanDescription] — что инструмент делает, для человека")
            .Description.ShouldNotBeNullOrWhiteSpace();
    }

    internal static IEnumerable<MethodInfo> ToolMethods() =>
        typeof(CharacterMcpTools).Assembly.GetTypes()
            .SelectMany(t => t.GetMethods(
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            .Where(m => m.GetCustomAttribute<McpServerToolAttribute>() is not null);
}
