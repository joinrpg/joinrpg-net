using JoinRpg.Common.WebComponents;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.Interfaces;
using JoinRpg.Web.Models.Characters;

namespace JoinRpg.Web.Models.CheckIn;

public class SecondRoleViewModel
{
    /// <param name="player">
    /// Полный профиль игрока со связями — карточке нужен доступ по проекту
    /// (<see cref="UserInfoExtended.GetAccess(ProjectInfo, UserIdentification?)"/>), а
    /// <see cref="ClaimInfo.Player"/> несёт профиль без связей (лёгкий <see cref="UserInfo"/>, #6350).
    /// </param>
    public SecondRoleViewModel(ClaimInfo claimInfo, UserInfoExtended player, ICurrentUserAccessor currentUser, UserProfileDetailsBuilder cardBuilder)
    {
        ArgumentNullException.ThrowIfNull(claimInfo);
        ArgumentNullException.ThrowIfNull(player);

        var projectInfo = claimInfo.ProjectInfo;
        // Ответственный заявки — всегда действующий мастер: снять мастера с проекта нельзя, пока
        // за ним числятся заявки (ProjectAccessService.RemoveAccess передаёт их другому).
        Master = new UserLinkViewModel(projectInfo.GetMasterById(claimInfo.Claim.ResponsibleMasterId).UserInfo);
        Navigation = CharacterNavigationViewModel.FromClaim(claimInfo.Character, claimInfo.ClaimId, currentUser.UserIdentification, CharacterNavigationPage.None);
        PlayerDetails = cardBuilder.Build(player, projectInfo, currentUser.UserIdentificationOrDefault, currentUser.IsAdmin);
        ClaimId = claimInfo.ClaimId.ClaimId;
        ProjectId = projectInfo.ProjectId.Value;
    }

    public SecondRoleViewModel() { } //For submit

    public CharacterNavigationViewModel? Navigation { get; }
    public UserProfileDetailsViewModel? PlayerDetails { get; }
    [Display(Name = "Ответственный мастер")]
    public UserLinkViewModel? Master { get; }

    public int ClaimId { get; set; }
    public int ProjectId { get; set; }

    [Display(Name = "Новая роль")]
    public CharacterIdentification? CharacterId { get; set; }
}
