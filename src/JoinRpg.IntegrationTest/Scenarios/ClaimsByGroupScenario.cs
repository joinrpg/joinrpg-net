using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Dal.Impl;
using JoinRpg.Data.Interfaces;
using JoinRpg.Data.Interfaces.Claims;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.IntegrationTest.TestInfrastructure;
using JoinRpg.Services.Interfaces;
using JoinRpg.Services.Interfaces.Characters;
using JoinRpg.Services.Interfaces.Projects;

namespace JoinRpg.IntegrationTest.Scenarios;

/// <summary>
/// Отбор заявок по группе не захватывает группы, в id которых искомый id входит как часть (#6766).
/// Id групп персонажа лежат строкой через запятую, поэтому проверяем на настоящем SQL.
/// </summary>
public class ClaimsByGroupScenario(JoinApplicationFactory factory) : IClassFixture<JoinApplicationFactory>
{
    [Theory]
    // {0} — id искомой группы
    [InlineData("{0}", true)]
    [InlineData("{0},999", true)]
    [InlineData("999,{0},998", true)]
    [InlineData("999,{0}", true)]
    [InlineData("{0}7", false)]
    [InlineData("7{0}", false)]
    [InlineData("999,7{0}7,998", false)]
    [InlineData("", false)]
    public async Task ClaimIsFoundOnlyByWholeGroupId(string groupListFormat, bool expected)
    {
        var (groupId, claimId, characterId) = await CreateClaim();

        // Id групп выдаёт БД, нужного совпадения сервисами не добиться — пишем список напрямую.
        using (var scope = factory.Services.CreateScope())
        {
            var updated = await scope.ServiceProvider.GetRequiredService<MyDbContext>().Database.ExecuteSqlCommandAsync(
                "UPDATE dbo.Characters SET ParentGroupsImpl_ListIds = @p0 WHERE CharacterId = @p1",
                string.Format(groupListFormat, groupId.CharacterGroupId),
                characterId.CharacterId);
            updated.ShouldBe(1);
        }

        using var readScope = factory.Services.CreateScope();
        var repository = readScope.ServiceProvider.GetRequiredService<IClaimsRepository>();

        var headers = await repository.GetClaimHeadersWithPlayer([groupId], ClaimStatusSpec.Active);
        var claims = await repository.GetClaimsForGroups(groupId.ProjectId, ClaimStatusSpec.Active, [groupId]);

        int[] expectedIds = expected ? [claimId.ClaimId] : [];
        headers.Select(claim => claim.ClaimId.ClaimId).ShouldBe(expectedIds);
        claims.Select(claim => claim.ClaimId).ShouldBe(expectedIds);
    }

    private async Task<(CharacterGroupIdentification GroupId, ClaimIdentification ClaimId, CharacterIdentification CharacterId)> CreateClaim()
    {
        UserIdentification masterId;
        ProjectIdentification projectId;
        UserIdentification playerId;
        using (var scope = factory.Services.CreateScope())
        {
            masterId = await TestUserProjectHelpers.CreateTestUserAsync(scope.ServiceProvider);
            projectId = await TestUserProjectHelpers.CreateProjectAsync(scope.ServiceProvider, masterId);
            playerId = await TestUserProjectHelpers.CreateTestUserAsync(scope.ServiceProvider);
        }

        var (groupId, characterId) = await factory.Services.RunAsAsync(masterId, async sp =>
        {
            var projectInfo = await sp.GetRequiredService<IProjectMetadataRepository>().GetProjectMetadata(projectId);
            await sp.GetRequiredService<IProjectService>().SetClaimSettings(
                projectId,
                projectInfo.ClaimSettings with { AutoAcceptClaims = false, IsAcceptingClaims = true });

            var characterId = await sp.GetRequiredService<ICharacterService>().AddCharacter(new AddCharacterRequest(
                projectId,
                ParentCharacterGroupIds: [],
                CharacterTypeInfo.Default(),
                FieldValues: FieldLayerContainer.Empty(projectInfo)));

            var groupId = await sp.GetRequiredService<ICharacterGroupService>().AddCharacterGroup(
                projectId, "Стража", isPublic: true, [projectInfo.GroupTree.RootGroupId], "");
            return (groupId, characterId);
        });

        var claimId = await factory.Services.RunAsAsync(playerId, async sp =>
        {
            var projectInfo = await sp.GetRequiredService<IProjectMetadataRepository>().GetProjectMetadata(projectId);
            return await sp.GetRequiredService<IClaimService>().AddClaimFromUser(
                characterId, "Хочу эту роль", FieldLayerContainer.Empty(projectInfo), sensitiveDataAllowed: false);
        });

        return (groupId, claimId, characterId);
    }
}
