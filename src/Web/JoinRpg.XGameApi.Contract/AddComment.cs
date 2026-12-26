namespace JoinRpg.XGameApi.Contract;

/// <summary>
/// New comment for a discussion
/// </summary>
public class AddCommentRequest
{
    /// <summary>
    /// Text, markdown. Can not be empty. Server appends the last paragraph "Отправлено через API" in italics
    /// to every comment, there is no way to turn it off. Do not add it yourself.
    /// </summary>
    public required string Text { get; set; }

    /// <summary>
    /// True if the player should see the comment, false if it is for masters only. Required, there is no default value.
    /// Comments in a forum thread hidden from players are never visible to them.
    /// </summary>
    public required bool IsVisibleToPlayer { get; set; }

    /// <summary>
    /// Comment to reply to, from the same discussion. Null or omitted if it is not a reply.
    /// Reply to a comment hidden from the player has to be hidden too.
    /// </summary>
    public int? ParentCommentId { get; set; }
}

/// <summary>
/// Comment that has been added. Its id is not returned: load the latest comments of the discussion if you need it.
/// </summary>
public class AddedComment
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
    /// Text as it was saved, source markdown, including the paragraph appended by server
    /// </summary>
    public required string Text { get; set; }
}
