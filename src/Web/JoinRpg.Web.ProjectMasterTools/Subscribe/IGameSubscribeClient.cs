namespace JoinRpg.Web.ProjectMasterTools.Subscribe;

public interface IGameSubscribeClient
{
    Task<SubscribeListViewModel> GetSubscribeForMaster(ProjectIdentification projectId, UserIdentification masterId);
    Task RemoveSubscription(ProjectIdentification projectId, int userSubscriptionsId);
    Task SaveGroupSubscription(ProjectIdentification projectId, EditSubscribeViewModel model);

    Task<ClaimSubscribeViewModel> GetSubscribeForClaim(ClaimIdentification claimId);
    Task<ClaimSubscribeViewModel> SubscribeClaimToUser(ClaimIdentification claimId);
    Task<ClaimSubscribeViewModel> UnsubscribeClaimToUser(ClaimIdentification claimId);
}
