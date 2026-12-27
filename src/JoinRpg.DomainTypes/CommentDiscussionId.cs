using System.Text.Json.Serialization;

namespace JoinRpg.DomainTypes;

/// <summary>
/// Обсуждение — лента комментариев заявки или темы форума.
/// </summary>
/// <remarks>
/// Не <c>IProjectEntityId</c>: id обсуждения уникален в БД сам по себе, проекта в нём нет, поэтому нет и
/// адреса (<c>IUriLocator</c>). Адресный id — <see cref="ProjectDiscussionIdentification"/>.
/// </remarks>
[method: JsonConstructor]
[TypedEntityId]
public partial record CommentDiscussionId(int Value);
