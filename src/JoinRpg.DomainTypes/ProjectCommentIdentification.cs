using System.Text.Json.Serialization;
using JoinRpg.DomainTypes.Interfaces;

namespace JoinRpg.DomainTypes;

/// <summary>
/// Комментарий вместе с проектом — адресуемый id, когда владелец обсуждения неизвестен (ADR036).
/// </summary>
/// <remarks>
/// Ведёт на редирект, который сам находит заявку или тему форума. Если владелец известен, бери
/// <c>ClaimCommentIdentification</c> или <c>ForumCommentIdentification</c>: у них прямой адрес с якорем.
/// Внутри домена комментарий обозначает <see cref="CommentId"/>. То, что комментарий действительно из этого
/// проекта, id не гарантирует.
/// </remarks>
[method: JsonConstructor]
[TypedEntityId]
public partial record ProjectCommentIdentification(ProjectIdentification ProjectId, int CommentId) : IProjectEntityId;
