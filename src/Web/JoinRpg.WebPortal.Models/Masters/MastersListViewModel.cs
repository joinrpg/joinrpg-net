using JoinRpg.Data.Interfaces;
using JoinRpg.Data.Interfaces.Claims;
using JoinRpg.Interfaces;
using JoinRpg.Web.ProjectMasterTools.Acl;
using JoinRpg.WebPortal.Models.Masters;

namespace JoinRpg.Web.Models.Masters;

public class MastersListViewModel
{
    public IReadOnlyCollection<AclViewModel> Masters { get; }

    /// <summary>Те же мастера, в том же порядке, — для JoinMoveControl в каждой строке.</summary>
    /// <remarks>
    /// Именно массив, а не <c>IReadOnlyCollection</c>: уходит параметром в WASM-остров, а Blazor
    /// передаёт туда runtime-тип значения. Collection expression в интерфейс даёт
    /// compiler-generated <c>&lt;&gt;z__ReadOnlyList</c> из этой сборки, которого в браузере нет (#5806).
    /// </remarks>
    public MasterMoveItemViewModel[] MoveItems { get; }

    public bool CanCurrentUserGrantRights { get; }

    public bool AnyoneElseCanGrantRights { get; }

    public int CurrentUserId { get; }

    public int ProjectId { get; }

    public MastersListViewModel(
        IReadOnlyCollection<ClaimCountByMaster> claims,
        ICurrentUserAccessor currentUser,
        ProjectInfo projectInfo,
        IReadOnlyCollection<ProjectMasterProfileDto> profiles,
        IReadOnlyDictionary<UserIdentification, UserInfoExtended> masterUsers,
        UserProfileDetailsBuilder cardBuilder)
    {
        Masters = [.. projectInfo.Masters.Select(master => new AclViewModel(
            master,
            masterUsers[master.UserId],
            claims.SingleOrDefault(c => c.MasterId == master.UserId.Value)?.ClaimCount ?? 0,
            projectInfo,
            GetAccessReason(master, currentUser.UserIdentificationOrDefault),
            currentUser.IsAdmin,
            cardBuilder)
        {
            Role = profiles.SingleOrDefault(p => p.UserId == master.UserId)?.Role.Value ?? "",
            IsPublic = master.IsPublic,
        })];

        MoveItems = [.. Masters.Select(m => new MasterMoveItemViewModel(m.MasterId, m.UserDetails.User.DisplayName, m.Role))];

        CanCurrentUserGrantRights = Masters.SingleOrDefault(acl => acl.UserId == currentUser.UserId)?.CanGrantRights ?? false;

        AnyoneElseCanGrantRights = Masters.Any(x => x.CanGrantRights && x.UserId != currentUser.UserId);

        CurrentUserId = currentUser.UserId;
        ProjectId = projectInfo.ProjectId.Value;
    }

    /// <summary>
    /// Причина доступа к профилю мастера — без связей <see cref="UserInfo"/>: в списке только действующие
    /// мастера проекта, поэтому каждому открыт доступ как со-мастеру. Различие «мастер/со-мастер»
    /// (бывшая проверка активной заявки в проекте) на этой странице сознательно убрано (#6356).
    /// </summary>
    private static UserProfileAccessReason GetAccessReason(ProjectMasterInfo master, UserIdentification? viewerId)
        => master.UserId == viewerId ? UserProfileAccessReason.ItsMe : UserProfileAccessReason.CoMaster;
}
