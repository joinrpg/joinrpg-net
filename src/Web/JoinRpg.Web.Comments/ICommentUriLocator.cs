namespace JoinRpg.Web.Comments;

/// <summary>
/// Адреса для компонентов обсуждения: куда отправлять формы.
/// </summary>
/// <remarks>
/// Ссылки на комментарий и обсуждение — <c>IUriLocator&lt;T&gt;</c> для <see cref="ProjectCommentIdentification"/>
/// и <see cref="ProjectDiscussionIdentification"/>.
///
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
}
