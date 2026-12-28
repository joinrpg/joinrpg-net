using System.Net;
using JoinRpg.IntegrationTest.TestInfrastructure;

namespace JoinRpg.IntegrationTest.Scenarios;

/// <summary>
/// В окружении без настроек MCP подключать нечего: страница-пояснение (#6887) не показывается.
/// </summary>
public class McpDisabledTests(JoinApplicationFactory factory) : IClassFixture<JoinApplicationFactory>
{
    [Fact]
    public async Task Get_IsNotFound()
    {
        var response = await factory.CreateClient().GetAsync("/mcp");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
