using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Forums;
using JoinRpg.XGameApi.Contract;

namespace JoinRpg.Mcp;

/// <summary>
/// Обсуждение в ответе <c>get_comments</c>. Смысл полей — в <see cref="DiscussionComments"/>, здесь отличаются
/// только id (ADR036 §6).
/// </summary>
public sealed class McpDiscussionComments
{
    public required ProjectDiscussionIdentification DiscussionId { get; init; }

    public required ClaimIdentification? ClaimId { get; init; }

    public required ForumThreadIdentification? ForumThreadId { get; init; }

    public required int TotalCount { get; init; }

    public required bool HasOlderComments { get; init; }

    public required McpComment[] Comments { get; init; }

    internal static McpDiscussionComments From(ProjectIdentification projectId, DiscussionComments discussion) => new()
    {
        DiscussionId = new ProjectDiscussionIdentification(projectId, discussion.DiscussionId),
        ClaimId = ClaimIdentification.FromOptional(projectId, discussion.ClaimId),
        ForumThreadId = ForumThreadIdentification.FromOptional(projectId, discussion.ForumThreadId),
        TotalCount = discussion.TotalCount,
        HasOlderComments = discussion.HasOlderComments,
        Comments = [.. discussion.Comments.Select(comment => McpComment.From(projectId, comment))],
    };
}

/// <inheritdoc cref="DiscussionComment"/>
public sealed class McpComment
{
    public required ProjectCommentIdentification CommentId { get; init; }

    public required ProjectCommentIdentification? ParentCommentId { get; init; }

    public required UserIdentification AuthorUserId { get; init; }

    public required string AuthorDisplayName { get; init; }

    public required bool IsCommentByPlayer { get; init; }

    public required bool IsVisibleToPlayer { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required string? Text { get; init; }

    public required CommentExtraActionEnum? ExtraAction { get; init; }

    public required McpCommentFinance? Finance { get; init; }

    internal static McpComment From(ProjectIdentification projectId, DiscussionComment comment) => new()
    {
        CommentId = new ProjectCommentIdentification(projectId, comment.CommentId),
        ParentCommentId = ProjectCommentIdentification.FromOptional(projectId, comment.ParentCommentId),
        AuthorUserId = new UserIdentification(comment.AuthorUserId),
        AuthorDisplayName = comment.AuthorDisplayName,
        IsCommentByPlayer = comment.IsCommentByPlayer,
        IsVisibleToPlayer = comment.IsVisibleToPlayer,
        CreatedAt = comment.CreatedAt,
        Text = comment.Text,
        ExtraAction = comment.ExtraAction,
        Finance = comment.Finance is { } finance
            ? new McpCommentFinance
            {
                MoneyAmount = finance.MoneyAmount,
                OperationType = finance.OperationType,
                State = finance.State,
                OperationDate = finance.OperationDate,
                LinkedClaimId = ClaimIdentification.FromOptional(projectId, finance.LinkedClaimId),
            }
            : null,
    };
}

/// <inheritdoc cref="CommentFinance"/>
public sealed class McpCommentFinance
{
    public required int MoneyAmount { get; init; }

    public required FinanceOperationTypeEnum OperationType { get; init; }

    public required FinanceOperationStateEnum State { get; init; }

    public required DateOnly OperationDate { get; init; }

    public required ClaimIdentification? LinkedClaimId { get; init; }
}

/// <summary>Отправленный комментарий в ответе <c>add_comment</c>.</summary>
public sealed class McpAddedComment
{
    public required ProjectDiscussionIdentification DiscussionId { get; init; }

    public required ClaimIdentification? ClaimId { get; init; }

    public required ForumThreadIdentification? ForumThreadId { get; init; }

    /// <summary>Сохранённый текст вместе с пометкой сервера.</summary>
    public required string Text { get; init; }

    /// <summary>Абсолютная ссылка на обсуждение: после отправки мастеру естественно его открыть.</summary>
    public required string DiscussionUrl { get; init; }

    internal static McpAddedComment From(
        ProjectIdentification projectId,
        AddedComment comment,
        IUriLocator<ProjectDiscussionIdentification> discussionLocator)
    {
        var discussionId = new ProjectDiscussionIdentification(projectId, comment.DiscussionId);
        return new()
        {
            DiscussionId = discussionId,
            ClaimId = ClaimIdentification.FromOptional(projectId, comment.ClaimId),
            ForumThreadId = ForumThreadIdentification.FromOptional(projectId, comment.ForumThreadId),
            Text = comment.Text,
            DiscussionUrl = discussionLocator.GetUri(discussionId).AbsoluteUri,
        };
    }
}
