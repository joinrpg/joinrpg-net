using JoinRpg.Common.PrimitiveTypes;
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
/// Повторная отправка формы заявки (#6346): вторая заявка того же игрока на тот же шаблон в
/// течение окна дедупликации отклоняется. Автоприём включён намеренно: он в том же запросе
/// увозит первую заявку со шаблона на созданного из него персонажа, и проверка обязана узнать
/// дубль по исходному шаблону — именно этот случай был в боевом инциденте.
/// </summary>
public class DoubleSubmitClaimScenario(JoinApplicationFactory factory) : IClassFixture<JoinApplicationFactory>
{
    [Fact]
    public async Task PlayerSubmitsClaimToSlotTwice_SecondSubmissionRejected()
    {
        UserIdentification masterId;
        UserIdentification playerId;
        ProjectIdentification projectId;
        using (var scope = factory.Services.CreateScope())
        {
            masterId = await TestUserProjectHelpers.CreateTestUserAsync(scope.ServiceProvider);
            projectId = await TestUserProjectHelpers.CreateProjectAsync(scope.ServiceProvider, masterId);
            playerId = await TestUserProjectHelpers.CreateTestUserAsync(scope.ServiceProvider);
        }

        // Мастер включает приём и автоприём заявок и создаёт шаблон.
        var slotId = await factory.Services.RunAsAsync(masterId, async sp =>
        {
            var projectInfo = await sp.GetRequiredService<IProjectMetadataRepository>().GetProjectMetadata(projectId);
            await sp.GetRequiredService<IProjectService>().SetClaimSettings(
                projectId,
                // StrictlyOneCharacter = false — конфигурация инцидента: в строгом проекте вторую
                // заявку и так отсекает правило OnlyOneCharacter, дедупликация нужна проекту,
                // где несколько заявок игрока легальны.
                projectInfo.ClaimSettings with { AutoAcceptClaims = true, IsAcceptingClaims = true, StrictlyOneCharacter = false });

            return await sp.GetRequiredService<ICharacterService>().AddCharacter(new AddCharacterRequest(
                projectId,
                ParentCharacterGroupIds: [],
                new CharacterTypeInfo(CharacterType.Slot, IsHot: false, SlotLimit: null, SlotName: "Стражник", CharacterVisibility.Public),
                FieldValues: FieldLayerContainer.Empty(projectInfo)));
        });

        var firstClaimId = await SubmitClaim(playerId, slotId);

        // Автоприём утвердил заявку и увёз её со шаблона на созданного из него персонажа.
        var firstClaim = await GetClaim(firstClaimId);
        firstClaim.ClaimStatus.ShouldBe(ClaimStatus.Approved);
        firstClaim.CharacterId.ShouldNotBe(slotId.CharacterId);

        _ = await Should.ThrowAsync<ClaimAlreadyPresentException>(() => SubmitClaim(playerId, slotId));

        // Заявка осталась одна.
        using var checkScope = factory.Services.CreateScope();
        var claims = await checkScope.ServiceProvider.GetRequiredService<IClaimsRepository>()
            .GetClaimsForPlayer(projectId, playerId, ClaimStatusSpec.Any);
        _ = claims.ShouldHaveSingleItem();
    }

    private async Task<ClaimIdentification> SubmitClaim(UserIdentification playerId, CharacterIdentification slotId)
        => await factory.Services.RunAsAsync(playerId, async sp =>
        {
            var projectInfo = await sp.GetRequiredService<IProjectMetadataRepository>()
                .GetProjectMetadata(slotId.ProjectId);
            return await sp.GetRequiredService<IClaimService>()
                .AddClaimFromUser(slotId, "хочу играть", FieldLayerContainer.Empty(projectInfo), sensitiveDataAllowed: false);
        });

    private async Task<DataModel.Claim> GetClaim(ClaimIdentification claimId)
    {
        using var scope = factory.Services.CreateScope();
        var claimsRepository = scope.ServiceProvider.GetRequiredService<IClaimsRepository>();
        return await claimsRepository.GetClaim(claimId)
            ?? throw new InvalidOperationException("Claim not found");
    }
}
