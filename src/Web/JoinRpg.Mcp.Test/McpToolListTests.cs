using ModelContextProtocol.Server;

namespace JoinRpg.Mcp.Test;

public class McpToolListTests
{
    // Сам список пользователи видят на /mcp/tools, а тест напоминает проверить текст в joinrpg-docs:
    // см. AGENTS.md в JoinRpg.Mcp.
    [Fact]
    public void ToolList_ChangesTogetherWithDocumentation()
    {
        var names = McpToolAnnotationsTests.ToolMethods()
            .Select(m => McpServerTool.Create(m, _ => throw new NotSupportedException("Инструмент не вызывается")).ProtocolTool.Name);

        names.ShouldBe(
            [
                "list_projects", "get_project_overview", "get_project_fields", "get_project_groups", "get_masters", "get_links",
                "list_characters", "search_characters", "get_characters", "create_character", "update_character_fields",
                "search_claims", "get_claims", "get_comments", "add_comment",
                "search_plots", "get_plots_for_target", "search_plot_elements", "get_plots", "get_plot_elements", "update_plot",
            ],
            ignoreOrder: true,
            "Список инструментов изменился. Обнови его в этом тесте и, если текст документации устарел, сразу открой черновик PR "
            + "(правила — в JoinRpg.Mcp/AGENTS.md): "
            + "https://docs.joinrpg.ru/ai_assistants/features.html "
            + "(docs/ai_assistants/features.rst в репозитории joinrpg/joinrpg-docs)");
    }
}
