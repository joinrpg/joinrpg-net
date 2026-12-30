using JoinRpg.Helpers;

namespace JoinRpg.DomainTypes.Comments;

public class JoinRpgConcealCommentException(string message = "Current user doesn't have permission to conceal this comment")
    : JoinRpgBaseException(message);

/// <summary>
/// Комментарий, на который отвечают, не найден в этой дискуссии: устаревшая страница или ошибочный id.
/// Отвечать в корень вместо него нельзя — ответ повис бы не под тем комментарием.
/// </summary>
public class ParentCommentNotFoundException(int parentCommentId) : JoinRpgEntityNotFoundException(parentCommentId, "Comment")
{
    public int ParentCommentId { get; } = parentCommentId;
}

/// <summary>
/// Ответ на скрытый от игрока комментарий просят сделать видимым игроку (ADR026 §5): игрок увидел бы
/// ответ на то, чего сам не видит. Отказ, а не молчаливое скрытие ответа.
/// </summary>
public class VisibleReplyToHiddenCommentException(int parentCommentId)
    : JoinRpgBaseException($"Reply to comment {parentCommentId} hidden from player can't be visible to player")
{
    public int ParentCommentId { get; } = parentCommentId;
}
