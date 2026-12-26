using System.Data.Entity.SqlServer;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.DomainTypes.Interfaces;
using LinqKit;

namespace JoinRpg.Dal.Impl.Repositories;

internal static class ClaimPredicates
{
    public static Expression<Func<Claim, bool>> GetClaimStatusPredicate(ClaimStatusSpec status)
    {
        return status switch
        {
            ClaimStatusSpec.Any => claim => true,
            ClaimStatusSpec.Active => c => c.ClaimStatus != ClaimStatus.DeclinedByMaster &&
                                        c.ClaimStatus != ClaimStatus.DeclinedByUser &&
                                        c.ClaimStatus != ClaimStatus.OnHold,
            ClaimStatusSpec.InActive => c => c.ClaimStatus == ClaimStatus.DeclinedByMaster ||
                                        c.ClaimStatus == ClaimStatus.DeclinedByUser ||
                                        c.ClaimStatus == ClaimStatus.OnHold,
            ClaimStatusSpec.Discussion => c => c.ClaimStatus == ClaimStatus.AddedByMaster ||
                                        c.ClaimStatus == ClaimStatus.AddedByUser ||
                                        c.ClaimStatus == ClaimStatus.Discussed,
            ClaimStatusSpec.OnHold => c => c.ClaimStatus == ClaimStatus.OnHold,
            ClaimStatusSpec.Approved => c =>
                                c.ClaimStatus == ClaimStatus.Approved ||
                                c.ClaimStatus == ClaimStatus.CheckedIn,
            ClaimStatusSpec.ReadyForCheckIn => c => c.ClaimStatus == ClaimStatus.Approved && c.CheckInDate == null,
            ClaimStatusSpec.CheckedIn => c => c.ClaimStatus == ClaimStatus.CheckedIn,
            ClaimStatusSpec.ActiveOrOnHold => c => c.ClaimStatus != ClaimStatus.DeclinedByMaster &&
                                        c.ClaimStatus != ClaimStatus.DeclinedByUser,
            ClaimStatusSpec.Declined => c => c.ClaimStatus == ClaimStatus.DeclinedByMaster ||
                                        c.ClaimStatus == ClaimStatus.DeclinedByUser,
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, null),
        };
    }

    public static Expression<Func<Claim, bool>> GetResponsible(int masterUserId) => claim => claim.ResponsibleMasterUserId == masterUserId;

    public static Expression<Func<Claim, bool>> GetForUser(UserIdentification userId)
    {
        var id = userId.Value;
        return claim => claim.PlayerUserId == id;
    }

    /// <summary>
    /// Активные заявки пользователя в активных (неархивных) проектах
    /// </summary>
    public static Expression<Func<Claim, bool>> GetMyActiveClaimsInActiveProjects(UserIdentification userId)
        => PredicateBuilder.New<Claim>()
            .And(GetForUser(userId))
            .And(GetClaimStatusPredicate(ClaimStatusSpec.Active))
            .And(claim => claim.Project.Active);

    public static Expression<Func<Claim, bool>> GetForProject(ProjectIdentification projectid)
    {
        var id = projectid.Value;
        return claim => claim.ProjectId == id;
    }

    public static Expression<Func<Claim, bool>> GetInGroupPredicate(IReadOnlyCollection<int> characterGroupsIds) =>
        claim => characterGroupsIds.Any(id => SqlFunctions.CharIndex(id.ToString(), claim.Character.ParentGroupsImpl.ListIds) > 0);

    public static Expression<Func<Claim, bool>> GetInGroupPredicate(IReadOnlyCollection<CharacterGroupIdentification> characterGroupsIds)
    {
        var (projectId, ids) = characterGroupsIds.ToIntListSameProject();
        var builder = PredicateBuilder.New<Claim>()
            .And(GetForProject(projectId))
            .And(GetInGroupPredicate(ids));
        return builder;
    }
}
