using JoinRpg.DomainTypes.Characters.Claims;

namespace JoinRpg.Data.Interfaces.Claims;

/// <summary>
/// Лёгкая строка для поиска заявок: без агрегата персонажа, полей и финансов.
/// </summary>
/// <param name="ClaimId">Заявка.</param>
/// <param name="CharacterId">Персонаж, на которого подана заявка.</param>
/// <param name="CharacterName">Имя персонажа.</param>
/// <param name="PlayerId">Игрок.</param>
/// <param name="PlayerDisplayName">
/// Отображаемое имя игрока. ФИО и email сюда намеренно не входят: искать по ним нельзя (#6664).
/// </param>
/// <param name="PlayerExtraNicknames">Прочие ники из профиля игрока.</param>
/// <param name="Status">Статус заявки.</param>
/// <param name="ResponsibleMasterId">Ответственный мастер.</param>
/// <param name="CreatedAt">Когда заявка подана.</param>
/// <param name="UpdatedAt">Когда заявка последний раз менялась.</param>
/// <param name="CommentDiscussionId">Обсуждение заявки.</param>
/// <param name="CharacterDirectGroupIds">Группы, в которых персонаж состоит напрямую.</param>
public record ClaimSearchEntry(
    ClaimIdentification ClaimId,
    CharacterIdentification CharacterId,
    string CharacterName,
    UserIdentification PlayerId,
    string PlayerDisplayName,
    string? PlayerExtraNicknames,
    ClaimStatus Status,
    UserIdentification ResponsibleMasterId,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    CommentDiscussionId CommentDiscussionId,
    IReadOnlyCollection<CharacterGroupIdentification> CharacterDirectGroupIds);
