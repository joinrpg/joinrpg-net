namespace JoinRpg.XGameApi.Contract;

/// <summary>
/// Result of claims search
/// </summary>
public class ClaimSearchResult
{
    /// <summary>
    /// How many claims match the filters. Could be greater than the number of returned claims.
    /// </summary>
    public required int TotalCount { get; set; }

    /// <summary>
    /// First 50 claims, recently updated first
    /// </summary>
    public required ClaimSearchItem[] Claims { get; set; }
}

/// <summary>
/// Claim in the search result
/// </summary>
public class ClaimSearchItem
{
    /// <summary>
    /// Claim id
    /// </summary>
    public required int ClaimId { get; set; }

    /// <summary>
    /// Character id
    /// </summary>
    public required int CharacterId { get; set; }

    /// <summary>
    /// Name of the character this claim is for
    /// </summary>
    public required string CharacterName { get; set; }

    /// <summary>
    /// Player user id
    /// </summary>
    public required int PlayerUserId { get; set; }

    /// <summary>
    /// Display name: nickname or, if it is not set, the part of email before "@". Never a full name.
    /// </summary>
    public required string PlayerDisplayName { get; set; }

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
    /// User id of the master responsible for this claim
    /// </summary>
    public required int ResponsibleMasterUserId { get; set; }

    /// <summary>
    /// Created (UTC)
    /// </summary>
    public required DateTime CreatedAt { get; set; }

    /// <summary>
    /// Last modified (UTC)
    /// </summary>
    public required DateTime UpdatedAt { get; set; }

    /// <summary>
    /// Id of the comment discussion of this claim
    /// </summary>
    public required int CommentDiscussionId { get; set; }
}

/// <summary>
/// Claim status filter. One value covers several claim statuses.
/// </summary>
public enum ClaimStatusFilterEnum
{
    /// <summary>
    /// All claims, including declined
    /// </summary>
    Any,

    /// <summary>
    /// Discussion + Approved
    /// </summary>
    Active,

    /// <summary>
    /// No decision yet: AddedByUser, AddedByMaster, Discussed
    /// </summary>
    Discussion,

    /// <summary>
    /// Approved, including CheckedIn
    /// </summary>
    Approved,

    /// <summary>
    /// In the waiting list
    /// </summary>
    OnHold,

    /// <summary>
    /// Declined by master or withdrawn by player. Does not include OnHold.
    /// </summary>
    Declined,
}
