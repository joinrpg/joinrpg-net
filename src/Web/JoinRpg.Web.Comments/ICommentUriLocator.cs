namespace JoinRpg.Web.Comments;

/// <summary>
/// Адреса для компонентов обсуждения: куда отправлять формы и ссылка на отдельный комментарий.
/// </summary>
/// <remarks>
/// Реализация одна — общий <c>UriLocator</c> (<c>JoinRpg.Web.UriLocators</c>, ADR032), и на сервере,
/// и в WASM. Компоненты обсуждения пока рендерятся статически (ADR026 §3), но если обсуждение
/// станет островом, отдельная клиентская реализация не понадобится.
/// </remarks>
public interface ICommentUriLocator
{
    /// <summary>
    /// Куда отправлять новый комментарий и ответ — одна точка для заявок и форума
    /// (<c>ForumController.CreateComment</c>).
    /// </summary>
    Uri GetCreateCommentUri(ProjectIdentification projectId);

    /// <summary>Куда отправлять скрытие комментария от игрока (<c>ForumController.ConcealComment</c>).</summary>
    Uri GetConcealCommentUri(ProjectIdentification projectId);

    /// <summary>Постоянная ссылка на комментарий — переход к нему из любого места.</summary>
    Uri GetCommentUri(ProjectIdentification projectId, CommentId commentId);

    /// <summary>
    /// Постоянная ссылка на обсуждение: своей страницы у него нет, редирект находит заявку или тему
    /// форума, где оно лежит.
    /// </summary>
    Uri GetDiscussionUri(ProjectIdentification projectId, CommentDiscussionId discussionId);
}
