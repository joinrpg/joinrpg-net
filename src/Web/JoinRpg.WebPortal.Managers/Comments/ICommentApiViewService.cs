using JoinRpg.XGameApi.Contract;

namespace JoinRpg.WebPortal.Managers.Comments;

/// <summary>
/// Общий слой над обсуждениями для x-game-api и MCP-инструментов (ADR012): заявки и темы форума.
/// Сам проверяет права мастера — вызывающая сторона может доверять результату.
/// </summary>
public interface ICommentApiViewService
{
    /// <summary>Сколько комментариев самое большее вернёт <see cref="GetCommentsOrDefault"/>.</summary>
    const int MaxComments = 50;

    /// <summary>
    /// Последние комментарии обсуждения, в том числе скрытые от игрока, — от старых к новым.
    /// Обсуждение прочитанным не отмечает.
    /// </summary>
    /// <param name="projectId">Проект, которому должно принадлежать обсуждение.</param>
    /// <param name="discussionId">Обсуждение заявки или темы форума.</param>
    /// <param name="limit">Сколько комментариев вернуть, от 1 до <see cref="MaxComments"/>.</param>
    /// <param name="beforeCommentId">Вернуть только комментарии старше этого; <c>null</c> — самые последние.</param>
    /// <returns>
    /// <c>null</c>, если обсуждения нет или оно из другого проекта: id обсуждения глобально уникален,
    /// и различать эти случаи значило бы раскрывать чужие обсуждения.
    /// </returns>
    /// <exception cref="JoinRpgEntityNotFoundException">
    /// Комментария <paramref name="beforeCommentId"/> нет в этом обсуждении.
    /// </exception>
    Task<DiscussionComments?> GetCommentsOrDefault(
        ProjectIdentification projectId,
        CommentDiscussionId discussionId,
        int limit = MaxComments,
        CommentId? beforeCommentId = null);

    /// <summary>
    /// Отправить комментарий от имени текущего пользователя. К тексту дописывается пометка об источнике
    /// (<see cref="CommentApiMarks"/>); отключить её вызывающий не может.
    /// </summary>
    /// <remarks>
    /// Только для мастеров: на сайте игрок тоже комментирует свою заявку, а здесь — нет.
    /// Правила родителя, блокировку и архив проверяет <c>ICommentDiscussionService.AddComment</c>, его отказы
    /// проходят наружу как есть.
    /// </remarks>
    /// <param name="projectId">Проект, которому должно принадлежать обсуждение.</param>
    /// <param name="discussionId">Обсуждение заявки или темы форума.</param>
    /// <param name="text">Текст, markdown.</param>
    /// <param name="isVisibleToPlayer">Виден ли комментарий игроку.</param>
    /// <param name="parentCommentId">Комментарий, на который это ответ; <c>null</c> — не ответ.</param>
    /// <param name="source">Откуда отправлен комментарий.</param>
    /// <returns>
    /// <c>null</c>, если обсуждения нет или оно из другого проекта, — как и у <see cref="GetCommentsOrDefault"/>.
    /// </returns>
    /// <exception cref="FieldRequiredException">Текст пустой или из одних пробелов.</exception>
    Task<AddedComment?> AddCommentOrDefault(
        ProjectIdentification projectId,
        CommentDiscussionId discussionId,
        string text,
        bool isVisibleToPlayer,
        CommentId? parentCommentId,
        CommentApiSource source);
}
