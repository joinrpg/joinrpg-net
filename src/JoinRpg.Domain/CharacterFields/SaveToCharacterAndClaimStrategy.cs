using JoinRpg.DomainTypes.Characters;

namespace JoinRpg.Domain.CharacterFields;

internal class SaveToCharacterAndClaimStrategy(Claim claim,
    Character character,
    UserIdentification currentUserId,
    IFieldDefaultValueGenerator generator,
    ProjectInfo projectInfo,
    IReadOnlyCollection<CharacterGroupIdentification> regularGroupIds) : CharacterExistsStrategyBase(claim,
    character,
    currentUserId,
    generator,
    projectInfo,
    regularGroupIds)
{
    protected new Claim Claim => base.Claim!; //Claim should always exists

    protected override FieldLayerContainer? BuildClaimFields(FieldLayerContainer working)
        => working.BoundTo(FieldBoundTo.Claim);

    protected override string CharacterNameFromPlayer() => Claim.Player.GetDisplayName();
}
