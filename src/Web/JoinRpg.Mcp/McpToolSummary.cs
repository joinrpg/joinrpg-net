using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Server;

namespace JoinRpg.Mcp;

/// <summary>Инструмент MCP-сервера в списке для людей (/mcp/tools).</summary>
/// <param name="Name">Имя инструмента, как его видит клиент.</param>
/// <param name="Description">Описание для человека.</param>
/// <param name="IsReadOnly">Только читает данные.</param>
/// <param name="Scopes">Права, без которых инструмент не сработает.</param>
public sealed record McpToolSummary(string Name, string Description, bool IsReadOnly, IReadOnlyCollection<string> Scopes)
{
    internal static McpToolSummary From(McpServerTool tool)
    {
        var writeScope = tool.Metadata.OfType<McpRequiredScopeAttribute>().SingleOrDefault()?.Scope;
        return new McpToolSummary(
            tool.ProtocolTool.Name,
            tool.Metadata.OfType<McpHumanDescriptionAttribute>().Single().Description,
            tool.ProtocolTool.Annotations?.ReadOnlyHint == true,
            // Чтение нужно всем: без него в согласии нет выбора проектов (см. McpScopes.Read).
            writeScope is null ? [McpScopes.Read] : [McpScopes.Read, writeScope]);
    }
}

public static class McpToolSummaryExtensions
{
    /// <summary>
    /// Все инструменты сервера — те же, что он отдаёт в <c>tools/list</c>. Если MCP выключен, список пуст.
    /// </summary>
    public static IReadOnlyCollection<McpToolSummary> GetJoinMcpTools(this IServiceProvider services)
        => [.. services.GetServices<McpServerTool>().Select(McpToolSummary.From)];
}
