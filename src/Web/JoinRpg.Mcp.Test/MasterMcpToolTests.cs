using System.Text.Json;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DataModel.Mocks.Fakes;
using JoinRpg.DomainTypes;
using JoinRpg.WebPortal.Managers.Projects;
using JoinRpg.XGameApi.Contract;
using ModelContextProtocol;

namespace JoinRpg.Mcp.Test;

public class MasterMcpToolTests
{
    private static ProjectMcpTools Tools => new(
        new FakeProjectApiViewService(), new FakeCurrentUserAccessor(), McpPersonalDataTests.CreateAuthContext("1"));

    /// <summary>В MCP enum'ы уходят строками: число модели ничего не говорит.</summary>
    [Fact]
    public async Task PermissionsAreStrings()
    {
        var result = await Tools.GetMasters(1);

        JsonSerializer.SerializeToElement(result, McpJsonUtilities.DefaultOptions)[0]
            .GetProperty("permissions").EnumerateArray().Select(p => p.GetString())
            .ShouldBe(["CanManageClaims"]);
    }

    [Fact]
    public async Task ProjectOutsideOfConsent_Throws()
        => (await Should.ThrowAsync<McpException>(() => Tools.GetMasters(2))).Message.ShouldContain("Доступ к проекту 2");

    private sealed class FakeProjectApiViewService : IProjectApiViewService
    {
        public Task<IReadOnlyCollection<ProjectMaster>> GetMasters(ProjectIdentification projectId)
            => Task.FromResult<IReadOnlyCollection<ProjectMaster>>(
            [
                new ProjectMaster
                {
                    UserId = 5,
                    DisplayName = "Вася",
                    Role = "Мастер по боёвке",
                    Description = null,
                    Permissions = [MasterPermissionApi.CanManageClaims],
                },
            ]);

        public Task<ProjectFieldsMetadata> GetFieldsMetadata(ProjectIdentification projectId) => throw new NotSupportedException();

        public Task<ProjectOverview> GetOverview(ProjectIdentification projectId) => throw new NotSupportedException();

        public Task<IEnumerable<ProjectHeader>> GetActiveProjects(UserIdentification userId) => throw new NotSupportedException();

        public Task<IEnumerable<ProjectHeader>> ListMasterProjects(UserIdentification userId) => throw new NotSupportedException();
    }
}
