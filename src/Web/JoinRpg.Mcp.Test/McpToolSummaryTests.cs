using Microsoft.Extensions.DependencyInjection;

namespace JoinRpg.Mcp.Test;

public class McpToolSummaryTests
{
    private static readonly IReadOnlyCollection<McpToolSummary> Tools = CreateServices().GetJoinMcpTools();

    [Fact]
    public void ReadingTool_NeedsOnlyReadScope()
    {
        var tool = Tools.Single(t => t.Name == "get_plots");

        tool.IsReadOnly.ShouldBeTrue();
        tool.Scopes.ShouldBe([McpScopes.Read]);
    }

    [Fact]
    public void WritingTool_NeedsReadAndItsOwnScope()
    {
        var tool = Tools.Single(t => t.Name == "update_plot");

        tool.IsReadOnly.ShouldBeFalse();
        tool.Scopes.ShouldBe([McpScopes.Read, McpScopes.PlotsWrite]);
    }

    private static ServiceProvider CreateServices()
    {
        var services = new ServiceCollection();
        _ = services.AddMcpServer().WithJoinTools<PlotMcpTools>();
        return services.BuildServiceProvider();
    }
}
