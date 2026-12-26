using JoinRpg.DomainTypes.Characters;
using JoinRpg.XGameApi.Contract;

namespace JoinRpg.WebPortal.Managers.Characters;

public static class CreateCharacterRequestMapper
{
    public static CharacterTypeInfo ToCharacterTypeInfo(CreateCharacterRequest request)
    {
        var characterType = MapCharacterType(request.CharacterType);
        var characterVisibility = MapCharacterVisibility(request.CharacterVisibility);
        return new CharacterTypeInfo(
            characterType,
            request.IsHot,
            request.SlotLimit,
            request.SlotName,
            characterVisibility,
            request.IsAcceptingClaims);
    }

    public static CharacterTypeInfo ToCharacterTypeInfo(CharacterSettingsRequest request)
        => new(
            MapCharacterType(request.CharacterType),
            request.IsHot,
            request.SlotLimit,
            request.SlotName,
            MapCharacterVisibility(request.CharacterVisibility),
            request.IsAcceptingClaims);

    public static CharacterType MapCharacterType(CharacterTypeApi type) => type switch
    {
        CharacterTypeApi.Player => CharacterType.Player,
        CharacterTypeApi.NonPlayer => CharacterType.NonPlayer,
        CharacterTypeApi.Slot => CharacterType.Slot,
        _ => throw new ArgumentException($"Unknown CharacterTypeApi value: {type}", nameof(type)),
    };

    public static CharacterVisibility MapCharacterVisibility(CharacterVisibilityApi visibility) => visibility switch
    {
        CharacterVisibilityApi.Public => CharacterVisibility.Public,
        CharacterVisibilityApi.PlayerHidden => CharacterVisibility.PlayerHidden,
        CharacterVisibilityApi.Private => CharacterVisibility.Private,
        _ => throw new ArgumentException($"Unknown CharacterVisibilityApi value: {visibility}", nameof(visibility)),
    };
}
