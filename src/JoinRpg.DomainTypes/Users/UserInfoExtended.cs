using JoinRpg.DomainTypes.ProjectMetadata;

namespace JoinRpg.DomainTypes.Users;

public record class UserInfoExtended(
    UserIdentification UserId,
    UserSocialNetworks Social,
    IReadOnlyCollection<UserClaimInfo> ActiveClaims,
    IReadOnlyCollection<ProjectIdentification> ActiveProjects,
    IReadOnlyCollection<ProjectIdentification> AllProjects,
    bool IsAdmin,
    UserAvatarSource? SelectedAvatar,
    Email Email,
    bool EmailConfirmed,
    UserFullName UserFullName,
    bool VerifiedProfileFlag,
    string? PhoneNumber,
    bool HasPassword,
    DateOnly? BirthDate = null,
    string? PassportData = null,
    string? RegistrationAddress = null,
    bool IsBastiliaMember = false)
    : UserInfo(UserId, Social, IsAdmin, SelectedAvatar, Email, EmailConfirmed, UserFullName, VerifiedProfileFlag, PhoneNumber, HasPassword, BirthDate, PassportData, RegistrationAddress, IsBastiliaMember)
{
    public UserProfileAccessReason GetAccess(UserInfoExtended? currentUser)
    {
        if (currentUser == null)
        {
            return UserProfileAccessReason.NoAccess;
        }
        if (currentUser.UserId == UserId)
        {
            return UserProfileAccessReason.ItsMe;
        }
        if (ActiveClaims.Select(x => x.ProjectId).Intersect(currentUser.ActiveProjects).Any())
        {
            return UserProfileAccessReason.Master;
        }
        if (ActiveProjects.Intersect(currentUser.ActiveProjects).Any())
        {
            return UserProfileAccessReason.CoMaster;
        }
        if (currentUser.IsAdmin)
        {
            return UserProfileAccessReason.Administrator;
        }
        return UserProfileAccessReason.NoAccess;
    }

    /// <summary>
    /// Почему мастер проекта <paramref name="currentProject"/> видит этот профиль.
    /// </summary>
    /// <param name="currentUserId">Кто смотрит: на свой профиль — <see cref="UserProfileAccessReason.ItsMe"/>.</param>
    public UserProfileAccessReason GetAccess(ProjectInfo currentProject, UserIdentification? currentUserId)
    {
        if (UserId == currentUserId)
        {
            return UserProfileAccessReason.ItsMe;
        }
        if (ActiveClaims.Any(x => x.ProjectId == currentProject.ProjectId))
        {
            return UserProfileAccessReason.Master;
        }
        // Только активные проекты: архивная игра не даёт доступа к персональным данным, в том числе со-мастерам.
        if (ActiveProjects.Contains(currentProject.ProjectId))
        {
            return UserProfileAccessReason.CoMaster;
        }
        return UserProfileAccessReason.NoAccess;
    }
}
