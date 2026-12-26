namespace JoinRpg.XGameApi.Contract;

/// <summary>
/// Claim of the character
/// </summary>
public class CharacterClaimHeader
{
    /// <summary>
    /// Claim id. Use claims API to get details
    /// </summary>
    public required int ClaimId { get; set; }

    //Need to duplicate here because of swagger limitation
    /// <summary>
    /// Claim status.
    /// 0 = AddedByUser,
    /// 1 = AddedByMaster,
    /// 2 = Approved,
    /// 3 = DeclinedByUser,
    /// 4 = DeclinedByMaster,
    /// 5 = Discussed,
    /// 6 = OnHold,
    /// 7 = CheckedIn
    /// </summary>
    public required ClaimStatusEnum Status { get; set; }

    /// <summary>
    /// Id of the comment discussion of this claim
    /// </summary>
    public required int CommentDiscussionId { get; set; }
}
