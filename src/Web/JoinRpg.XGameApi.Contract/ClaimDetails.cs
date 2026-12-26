namespace JoinRpg.XGameApi.Contract;

/// <summary>
/// Full claim info
/// </summary>
public record ClaimDetails(int ClaimId, int CharacterId, PlayerContacts PlayerContacts, ClaimStatusEnum Status)
{
    /// <summary>
    /// Name of the character this claim is for
    /// </summary>
    public required string CharacterName { get; init; }

    /// <summary>
    /// Player user id
    /// </summary>
    public required int PlayerUserId { get; init; }

    /// <summary>
    /// Display name: nickname or, if it is not set, the part of email before "@". Never a full name.
    /// </summary>
    public required string PlayerDisplayName { get; init; }

    /// <summary>
    /// User id of the master responsible for this claim
    /// </summary>
    public required int ResponsibleMasterUserId { get; init; }

    /// <summary>
    /// Created (UTC)
    /// </summary>
    public required DateTime CreatedAt { get; init; }

    /// <summary>
    /// Last modified (UTC)
    /// </summary>
    public required DateTime UpdatedAt { get; init; }

    /// <summary>
    /// Id of the comment discussion of this claim
    /// </summary>
    public required int CommentDiscussionId { get; init; }

    //Need to duplicate here because of swagger limitation
    /// <summary>
    /// Why master declined the claim. null, if claim is not declined by master.
    /// 0 = Unavailable,
    /// 1 = Refused,
    /// 2 = NotRespond,
    /// 3 = Removed,
    /// 4 = NotSuitable,
    /// 5 = NotImplementable
    /// </summary>
    public required ClaimDenialReasonEnum? DenialReason { get; init; }

    /// <summary>
    /// When master approved the claim last time (UTC). null, if it never happened.
    /// The date is kept after later status changes, see Status for the current state
    /// </summary>
    public required DateTime? MasterAcceptedAt { get; init; }

    /// <summary>
    /// When master declined the claim last time (UTC). null, if it never happened.
    /// The date is kept after the claim is restored, see Status for the current state
    /// </summary>
    public required DateTime? MasterDeclinedAt { get; init; }

    /// <summary>
    /// When player withdrew the claim last time (UTC). null, if it never happened.
    /// The date is kept after the claim is restored, see Status for the current state
    /// </summary>
    public required DateTime? PlayerDeclinedAt { get; init; }

    /// <summary>
    /// When player was checked in last time (UTC). null, if it never happened.
    /// See Status for the current state
    /// </summary>
    public required DateTime? CheckedInAt { get; init; }

    /// <summary>
    /// Field values as this claim sees them: values from the claim override values from the character.
    /// While claim is not approved, only public fields of the character are included.
    /// </summary>
    public required FieldValue[] Fields { get; init; }

    /// <summary>
    /// How much is already paid
    /// </summary>
    public required int FeePaid { get; init; }

    /// <summary>
    /// How much is left to pay. Negative, if overpaid
    /// </summary>
    public required int FeeDue { get; init; }

    /// <summary>
    /// true — claim fee paid in full
    /// </summary>
    public required bool PaidInFull { get; init; }
}

public enum ClaimStatusEnum
{
    AddedByUser,
    AddedByMaster,
    Approved,
    DeclinedByUser,
    DeclinedByMaster,
    Discussed,
    OnHold,
    CheckedIn,
}

/// <summary>
/// Why master declined the claim
/// </summary>
public enum ClaimDenialReasonEnum
{
    /// <summary>
    /// Masters can not offer the desired character
    /// </summary>
    Unavailable,

    /// <summary>
    /// Player refused, but did not withdraw the claim
    /// </summary>
    Refused,

    /// <summary>
    /// Player does not respond
    /// </summary>
    NotRespond,

    /// <summary>
    /// Masters removed player from the character
    /// </summary>
    Removed,

    /// <summary>
    /// Player is not welcome at this game
    /// </summary>
    NotSuitable,

    /// <summary>
    /// Player did not meet participation conditions or did not pay the fee
    /// </summary>
    NotImplementable,
}
