using System.Text.Json;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DataModel.Mocks.Fakes;
using JoinRpg.DomainTypes;
using JoinRpg.WebPortal.Managers.Projects;
using JoinRpg.XGameApi.Contract;
using ProjectFieldInfo = JoinRpg.XGameApi.Contract.ProjectFieldInfo;
using ProjectFieldVariant = JoinRpg.XGameApi.Contract.ProjectFieldVariant;

namespace JoinRpg.Mcp.Test;

public class ProjectMcpToolsTests
{
    private static ProjectMcpTools Tools => new(
        new FakeProjectApiViewService(), new FakeCurrentUserAccessor(), McpPersonalDataTests.CreateAuthContext("1"));

    /// <summary>В MCP enum'ы уходят строками: число модели ничего не говорит.</summary>
    [Fact]
    public async Task PermissionsAreStrings()
    {
        var result = await Tools.GetMasters(new(1));

        var master = JsonSerializer.SerializeToElement(result, McpToolRegistration.SerializerOptions)[0];
        master.GetProperty("userId").GetString().ShouldBe("UserId(5)");
        master.GetProperty("permissions").EnumerateArray().Select(p => p.GetString()).ShouldBe(["CanManageClaims"]);
        master.TryGetProperty("description", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task ListProjects_ReturnsOnlyGranted()
        => (await Tools.ListProjects()).ShouldHaveSingleItem().ProjectId.ShouldBe(new ProjectIdentification(1));

    [Fact]
    public async Task Overview_IdsAreTyped()
    {
        var overview = await Tools.GetProjectOverview(new(1));

        overview.ProjectId.ShouldBe(new ProjectIdentification(1));

        var list = overview.Fields[0];
        list.ProjectFieldId.ShouldBe(new ProjectFieldIdentification(1, 2));
        list.SpecialGroupId.ShouldBe(new CharacterGroupIdentification(1, 20));
        list.ShowForGroupIds.ShouldBe([new CharacterGroupIdentification(1, 21)]);
        var variant = list.ValueList.ShouldNotBeNull().ShouldHaveSingleItem();
        variant.ProjectFieldVariantId.ShouldBe(new ProjectFieldVariantIdentification(1, 2, 3));
        variant.CharacterGroupId.ShouldBe(new CharacterGroupIdentification(1, 22));

        var text = overview.Fields[1];
        text.ValueList.ShouldBeNull();
        text.SpecialGroupId.ShouldBeNull();

        var group = overview.Groups.ShouldHaveSingleItem();
        group.CharacterGroupId.ShouldBe(new CharacterGroupIdentification(1, 20));
        group.DirectParentGroupIds.ShouldBe([new CharacterGroupIdentification(1, 19)]);
    }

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

        public Task<ProjectOverview> GetOverview(ProjectIdentification projectId) => Task.FromResult(new ProjectOverview
        {
            ProjectId = 1,
            ProjectName = "Игра",
            Fields =
            [
                new ProjectFieldInfo
                {
                    ProjectFieldId = 2,
                    FieldName = "Раса",
                    FieldType = "Dropdown",
                    SpecialGroupId = 20,
                    ShowForGroupIds = [21],
                    ValueList = [new ProjectFieldVariant { ProjectFieldVariantId = 3, Label = "Эльф", CharacterGroupId = 22 }],
                },
                new ProjectFieldInfo { ProjectFieldId = 4, FieldName = "Имя", FieldType = "String", ShowForGroupIds = [], ValueList = [] },
            ],
            Groups =
            [
                new ProjectOverviewGroup { CharacterGroupId = 20, CharacterGroupName = "Раса", DirectParentGroupIds = [19], IsSpecial = true },
            ],
        });

        public Task<IEnumerable<ProjectHeader>> GetActiveProjects(UserIdentification userId) => throw new NotSupportedException();

        public Task<IEnumerable<ProjectHeader>> ListMasterProjects(UserIdentification userId)
            => Task.FromResult<IEnumerable<ProjectHeader>>(
                [new() { ProjectId = 1, ProjectName = "Игра" }, new() { ProjectId = 2, ProjectName = "Не выбранная" }]);
    }
}
