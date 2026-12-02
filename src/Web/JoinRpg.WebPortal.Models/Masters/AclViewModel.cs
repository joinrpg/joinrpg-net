using JoinRpg.Interfaces;
using JoinRpg.Web.ProjectCommon;
using JoinRpg.Web.ProjectCommon.Masters;

namespace JoinRpg.WebPortal.Models.Masters;

public class AclViewModel
{
    [Display(Name = "Мастер")]
    public UserProfileDetailsViewModel UserDetails { get; }

    public IReadOnlyCollection<CharacterGroupLinkSlimViewModel> ResponsibleFor { get; } = [];

    [Display(Name = "Проект")]
    public int ProjectId { get; }

    [Display(Name = "Игра")]
    public string ProjectName { get; }

    [Display(Name = "Заявок")]
    public int ClaimsCount { get; }

    public int UserId { get; }

    /// <summary>Мастер в проекте как сущность — для перестановки (ADR019, §5).</summary>
    public ProjectMasterIdentification MasterId => new(new ProjectIdentification(ProjectId), UserId);
    public PermissionBadgeViewModel[] Badges { get; }

    // Профиль мастера (ADR019, §4) — для таблицы мастеров. Правится на странице мастера.
    public string Role { get; init; } = "";
    public bool IsPublic { get; init; } = true;

    /// <summary>Мастер снят с проекта: на странице правки его возвращают, выдав права (ADR019, §1).</summary>
    public bool IsFormerMaster { get; init; }

    /// <summary>Может ли текущий пользователь менять права (а не только профиль — свой профиль мастер правит сам).</summary>
    public bool CanEditPermissions { get; set; } = true;

    public bool CanGrantRights => Badges.Single(b => b.Permission == Permission.CanGrantRights).Value;

    // For Add/Edit pages: needs full User entity for detailed profile display
    public AclViewModel(ProjectInfo projectInfo, UserInfoExtended targetUser, ICurrentUserAccessor currentUserAccessor, UserProfileDetailsBuilder cardBuilder)
    {
        UserDetails = cardBuilder.Build(targetUser, projectInfo, currentUserAccessor.UserIdentificationOrDefault, currentUserAccessor.IsAdmin);
        ProjectId = projectInfo.ProjectId;
        ProjectName = projectInfo.ProjectName;
        UserId = targetUser.UserId;
        Badges = projectInfo.GetPermissionViewModels(targetUser.UserId);
    }

    // For edit/delete master pages
    public AclViewModel(ProjectMasterInfo master, UserInfoExtended masterUser, int claimsCount, ProjectInfo projectInfo, ICurrentUserAccessor currentUserAccessor, UserProfileDetailsBuilder cardBuilder)
        : this(master, masterUser, claimsCount, projectInfo,
            masterUser.GetAccess(projectInfo, currentUserAccessor.UserIdentificationOrDefault),
            currentUserAccessor.IsAdmin,
            cardBuilder)
    {
    }

    /// <summary>
    /// Строка таблицы мастеров с готовой причиной доступа к профилю: её считает вызывающий
    /// (<see cref="JoinRpg.Web.Models.Masters.MastersListViewModel"/>), не читая связи <paramref name="masterUser"/>.
    /// </summary>
    public AclViewModel(ProjectMasterInfo master, UserInfoExtended masterUser, int claimsCount, ProjectInfo projectInfo, UserProfileAccessReason accessReason, bool viewAsAdmin, UserProfileDetailsBuilder cardBuilder)
    {
        UserDetails = cardBuilder.Build(masterUser, accessReason, viewAsAdmin);
        UserId = master.UserId.Value;
        ProjectId = projectInfo.ProjectId;
        ProjectName = projectInfo.ProjectName;
        Badges = projectInfo.GetPermissionViewModels(master.UserId);
        ClaimsCount = claimsCount;
        ResponsibleFor = [.. projectInfo.GroupTree.ResponsibleMasterRules
            .Where(g => g.ResponsibleMasterId == master.UserId && g.IsActive)
            .Select(g => new CharacterGroupLinkSlimViewModel(g))];
    }
}
