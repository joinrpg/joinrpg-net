using System.Text.Json.Serialization;

namespace JoinRpg.DomainTypes;

/// <summary>
/// Комментарий в обсуждении заявки или темы форума (ADR026).
/// </summary>
/// <remarks>
/// Не <c>IProjectEntityId</c> — по той же причине, что и <see cref="CommentDiscussionId"/>: id уникален
/// в БД сам по себе, проекта в нём нет, поэтому нет и адреса. Адресные id
/// (<c>ClaimCommentIdentification</c>, <c>ForumCommentIdentification</c>) строит владелец:
/// <c>CommentDiscussionOwner.GetCommentIdentification</c>. Если известен только проект —
/// <see cref="ProjectCommentIdentification"/>.
/// </remarks>
[method: JsonConstructor]
[TypedEntityId]
public partial record CommentId(int Value);
