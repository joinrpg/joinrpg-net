using JoinRpg.Common.PrimitiveTypes.Users;
using JoinRpg.Domain.Access;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.Web.ProjectCommon;

namespace JoinRpg.Web.Models.Characters;

public class EditCharacterViewModel : CharacterViewModelBase
{
    public int CharacterId { get; set; }

    [ReadOnly(true)]
    public CharacterNavigationViewModel Navigation { get; set; } = null!;

    [ReadOnly(true)]
    public bool IsActive { get; private set; }

    [ReadOnly(true)]
    public int ActiveClaimsCount { get; private set; }

    [ReadOnly(true)]
    public bool HasApprovedClaim { get; private set; }

    [ReadOnly(true)]
    public bool IsDefaultTemplate { get; private set; }

    public EditCharacterViewModel Fill(
        CharacterInfo character,
        UserIdentification currentUserId,
        IReadOnlyDictionary<UserIdentification, UserInfoHeader> fieldUsers,
        CreateUpdateMarksInfo marks)
    {
        Navigation = CharacterNavigationViewModel.FromCharacter(character,
            CharacterNavigationPage.Editing,
            currentUserId);
        FillFields(
            character.ProjectInfo,
            CustomFieldsViewModel.ForCharacter(character, AccessArgumentsFactory.Create(character, currentUserId), fieldUsers));

        ActiveClaimsCount = character.ActiveClaimsCount;
        IsActive = character.IsActive;
        HasApprovedClaim = character.ApprovedClaim is not null;

        CharacterTypeInfo = character.CharacterTypeInfo;

        Marks = marks.ToViewModel();

        IsDefaultTemplate = character.ProjectInfo.ClaimSettings.DefaultTemplate == character.Id;

        return this;
    }

    /// <summary>Кто и когда создал и последним менял персонажа.</summary>
    [ReadOnly(true)]
    public CreateUpdateMarksViewModel Marks { get; private set; } = null!;
}
