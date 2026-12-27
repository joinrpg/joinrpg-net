using System.Text.Json.Serialization;
using JoinRpg.DomainTypes.Interfaces;

namespace JoinRpg.DomainTypes;

/// <summary>
/// Обсуждение вместе с проектом — адресуемый id (ADR036).
/// </summary>
/// <remarks>
/// Своей страницы у обсуждения нет: адрес ведёт на редирект, который находит заявку или тему форума.
/// Внутри домена обсуждение обозначает <see cref="CommentDiscussionId"/>. То, что обсуждение действительно из
/// этого проекта, id не гарантирует.
/// </remarks>
[method: JsonConstructor]
[TypedEntityId]
public partial record ProjectDiscussionIdentification(ProjectIdentification ProjectId, int DiscussionId) : IProjectEntityId;
