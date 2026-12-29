using System.Net;
using JoinRpg.Data.Interfaces;
using JoinRpg.IntegrationTest.TestInfrastructure;
using JoinRpg.Services.Interfaces.Projects;

namespace JoinRpg.IntegrationTest.Scenarios.XApi;

/// <summary>
/// Список групп проекта в x-game-api (#6667).
/// </summary>
[Collection("XApi")]
public class XApiGroupsTests(XApiMasterFixture fixture)
{
    [Fact]
    public async Task ReturnsHierarchyAndSpecialGroups()
    {
        var projectId = await fixture.CreateNewProject(fixture.MasterUserId);
        var fieldId = await fixture.CreateField(fixture.MasterUserId, projectId, ProjectFieldType.Dropdown, "Раса");
        _ = await fixture.CreateFieldVariant(fixture.MasterUserId, fieldId, "Эльф");
        var (root, parent, child) = await fixture.Factory.Services.RunAsAsync(fixture.MasterUserId, async sp =>
        {
            var groups = sp.GetRequiredService<ICharacterGroupService>();
            var root = (await sp.GetRequiredService<IProjectMetadataRepository>().GetProjectMetadata(projectId)).GroupTree.RootGroupId;
            var parent = await groups.AddCharacterGroup(projectId, "Двор", isPublic: true, [root], "");
            var child = await groups.AddCharacterGroup(projectId, "Стража", isPublic: false, [parent], "");
            return (root, parent, child);
        });

        var result = await fixture.MasterClient.GetGroupsAsync(projectId);

        result.Single(g => g.CharacterGroupId == root.CharacterGroupId).DirectParentGroupIds.ShouldBeEmpty();
        var parentGroup = result.Single(g => g.CharacterGroupId == parent.CharacterGroupId);
        parentGroup.CharacterGroupName.ShouldBe("Двор");
        parentGroup.DirectParentGroupIds.ShouldBe([root.CharacterGroupId]);
        parentGroup.IsSpecial.ShouldBeFalse();
        result.Single(g => g.CharacterGroupId == child.CharacterGroupId)
            .DirectParentGroupIds.ShouldBe([parent.CharacterGroupId]);
        result.Count(g => g.IsSpecial).ShouldBe(2);
    }

    [Fact]
    public async Task WithoutAuth_Returns401()
        => (await fixture.AnonymousXApiClient.GetRawAsync($"/x-game-api/{fixture.ProjectId.Value}/groups"))
            .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

    [Fact]
    public async Task NotMaster_Returns403()
    {
        using var scope = fixture.Factory.Services.CreateScope();
        var (otherUserId, _) = await TestUserProjectHelpers.CreateTestUserWithEmailAsync(scope.ServiceProvider);
        var foreignProjectId = await fixture.CreateNewProject(otherUserId);

        (await fixture.MasterClient.GetRawAsync($"/x-game-api/{foreignProjectId.Value}/groups"))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}
