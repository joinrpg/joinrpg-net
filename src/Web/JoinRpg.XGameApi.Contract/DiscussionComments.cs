namespace JoinRpg.XGameApi.Contract;

/// <summary>
/// Comments of a discussion. A discussion belongs either to a claim or to a forum thread:
/// exactly one of <see cref="ClaimId"/> and <see cref="ForumThreadId"/> is set.
/// </summary>
public class DiscussionComments
{
    /// <summary>
    /// Discussion id
    /// </summary>
    public required int DiscussionId { get; set; }

    /// <summary>
    /// Claim that owns the discussion. Null for forum discussions.
    /// </summary>
    public required int? ClaimId { get; set; }

    /// <summary>
    /// Forum thread that owns the discussion. Null for claim discussions.
    /// </summary>
    public required int? ForumThreadId { get; set; }

    /// <summary>
    /// How many comments the whole discussion has, including those not returned
    /// </summary>
    public required int TotalCount { get; set; }

    /// <summary>
    /// True if there are comments older than the returned ones.
    /// To read them, pass the id of the first returned comment as beforeCommentId.
    /// </summary>
    public required bool HasOlderComments { get; set; }

    /// <summary>
    /// Comments, oldest first
    /// </summary>
    public required DiscussionComment[] Comments { get; set; }
}

/// <summary>
/// Comment in a discussion
/// </summary>
public class DiscussionComment
{
    /// <summary>
    /// Comment id
    /// </summary>
    public required int CommentId { get; set; }

    /// <summary>
    /// Comment this one replies to. Null if it is not a reply. The parent may be missing from the
    /// returned comments if it is older than they are.
    /// </summary>
    public required int? ParentCommentId { get; set; }

    /// <summary>
    /// Author user id
    /// </summary>
    public required int AuthorUserId { get; set; }

    /// <summary>
    /// Display name: nickname or, if it is not set, the part of email before "@". Never a full name.
    /// </summary>
    public required string AuthorDisplayName { get; set; }

    /// <summary>
    /// True if written by a player, false if written by a master
    /// </summary>
    public required bool IsCommentByPlayer { get; set; }

    /// <summary>
    /// False if the comment is visible to masters only: either the comment itself or the whole forum thread
    /// is hidden from players. Do not disclose such comments to players.
    /// </summary>
    public required bool IsVisibleToPlayer { get; set; }

    /// <summary>
    /// Created (UTC). Old forum comments have only a date, without time.
    /// </summary>
    public required DateTime CreatedAt { get; set; }

    /// <summary>
    /// Text, source markdown. Could be null or empty, for example if the comment only records an action.
    /// </summary>
    public required string? Text { get; set; }

    //Need to duplicate here because of swagger limitation
    /// <summary>
    /// Action with the claim recorded by this comment, null if it is just a comment.
    /// 0 = ApproveFinance,
    /// 1 = RejectFinance,
    /// 2 = ApproveByMaster,
    /// 3 = DeclineByMaster,
    /// 4 = RestoreByMaster,
    /// 5 = MoveByMaster,
    /// 6 = DeclineByPlayer,
    /// 7 = ChangeResponsible,
    /// 8 = NewClaim,
    /// 9 = OnHoldByMaster,
    /// 10 = FeeChanged,
    /// 11 = CheckedIn,
    /// 12 = SecondRole,
    /// 13 = OutOfGame,
    /// 14 = RequestPreferential,
    /// 15 = PaidFee,
    /// 16 = RefundFee,
    /// 17 = TransferReceived,
    /// 18 = TransferSent,
    /// 19 = InvitationAcceptedByPlayer,
    /// 20 = RestoredFromNotifications,
    /// 21 = RestoredFromExport
    /// </summary>
    public required CommentExtraActionEnum? ExtraAction { get; set; }

    /// <summary>
    /// Finance operation this comment belongs to, null if there is none
    /// </summary>
    public required CommentFinance? Finance { get; set; }
}

/// <summary>
/// Finance operation of a comment
/// </summary>
public class CommentFinance
{
    /// <summary>
    /// Amount. Negative if money leaves the claim (refund, outgoing transfer), zero for preferential fee request.
    /// Counts as paid only if <see cref="State"/> is Approved.
    /// </summary>
    public required int MoneyAmount { get; set; }

    //Need to duplicate here because of swagger limitation
    /// <summary>
    /// Operation type.
    /// 0 = PreferentialFeeRequest,
    /// 1 = Submit,
    /// 2 = Online,
    /// 3 = Refund,
    /// 4 = TransferSent,
    /// 5 = TransferReceived
    /// </summary>
    public required FinanceOperationTypeEnum OperationType { get; set; }

    //Need to duplicate here because of swagger limitation
    /// <summary>
    /// Current state of the operation.
    /// 0 = Approved,
    /// 1 = Proposed,
    /// 2 = Declined,
    /// 3 = Invalid,
    /// 4 = Expired
    /// </summary>
    public required FinanceOperationStateEnum State { get; set; }

    /// <summary>
    /// Calendar date of the operation, without time and time zone
    /// </summary>
    public required DateOnly OperationDate { get; set; }

    /// <summary>
    /// For transfers: the other claim of the same project, which money came from (TransferReceived)
    /// or went to (TransferSent). Null for other operations.
    /// </summary>
    public required int? LinkedClaimId { get; set; }
}

/// <summary>
/// Action with the claim recorded by a comment
/// </summary>
public enum CommentExtraActionEnum
{
    /// <summary>
    /// Finance operation approved
    /// </summary>
    ApproveFinance = 0,

    /// <summary>
    /// Finance operation declined
    /// </summary>
    RejectFinance = 1,

    /// <summary>
    /// Claim approved by master
    /// </summary>
    ApproveByMaster = 2,

    /// <summary>
    /// Claim declined by master
    /// </summary>
    DeclineByMaster = 3,

    /// <summary>
    /// Claim restored by master
    /// </summary>
    RestoreByMaster = 4,

    /// <summary>
    /// Claim moved to another character by master
    /// </summary>
    MoveByMaster = 5,

    /// <summary>
    /// Claim withdrawn by player
    /// </summary>
    DeclineByPlayer = 6,

    /// <summary>
    /// Responsible master changed
    /// </summary>
    ChangeResponsible = 7,

    /// <summary>
    /// Claim created
    /// </summary>
    NewClaim = 8,

    /// <summary>
    /// Claim put into the waiting list by master
    /// </summary>
    OnHoldByMaster = 9,

    /// <summary>
    /// Fee set manually
    /// </summary>
    FeeChanged = 10,

    /// <summary>
    /// Player checked in at the game
    /// </summary>
    CheckedIn = 11,

    /// <summary>
    /// Player got a second role
    /// </summary>
    SecondRole = 12,

    /// <summary>
    /// Player left the game
    /// </summary>
    OutOfGame = 13,

    /// <summary>
    /// Preferential fee requested
    /// </summary>
    RequestPreferential = 14,

    /// <summary>
    /// Fee paid
    /// </summary>
    PaidFee = 15,

    /// <summary>
    /// Fee refunded
    /// </summary>
    RefundFee = 16,

    /// <summary>
    /// Money received from another claim
    /// </summary>
    TransferReceived = 17,

    /// <summary>
    /// Money sent to another claim
    /// </summary>
    TransferSent = 18,

    /// <summary>
    /// Player accepted the invitation
    /// </summary>
    InvitationAcceptedByPlayer = 19,

    /// <summary>
    /// Claim state restored from notifications after data loss
    /// </summary>
    RestoredFromNotifications = 20,

    /// <summary>
    /// Claim fields restored from an export after data loss
    /// </summary>
    RestoredFromExport = 21,
}

/// <summary>
/// Finance operation type
/// </summary>
public enum FinanceOperationTypeEnum
{
    /// <summary>
    /// Request for preferential fee
    /// </summary>
    PreferentialFeeRequest = 0,

    /// <summary>
    /// Payment in cash or by a custom payment type
    /// </summary>
    Submit = 1,

    /// <summary>
    /// Online payment
    /// </summary>
    Online = 2,

    /// <summary>
    /// Refund
    /// </summary>
    Refund = 3,

    /// <summary>
    /// Money sent to another claim
    /// </summary>
    TransferSent = 4,

    /// <summary>
    /// Money received from another claim
    /// </summary>
    TransferReceived = 5,
}

/// <summary>
/// Finance operation state
/// </summary>
public enum FinanceOperationStateEnum
{
    /// <summary>
    /// Approved
    /// </summary>
    Approved = 0,

    /// <summary>
    /// Waiting for approval by master or bank
    /// </summary>
    Proposed = 1,

    /// <summary>
    /// Declined
    /// </summary>
    Declined = 2,

    /// <summary>
    /// Invalid, typically an online payment unknown to the bank
    /// </summary>
    Invalid = 3,

    /// <summary>
    /// Payment was started but not finished in time
    /// </summary>
    Expired = 4,
}
