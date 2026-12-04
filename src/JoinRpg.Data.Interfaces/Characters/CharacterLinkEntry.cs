using JoinRpg.DomainTypes.Characters;

namespace JoinRpg.Data.Interfaces.Characters;

/// <summary>
/// Персонаж для директив в тексте вводных (<c>%персонаж</c>, <c>%контакты</c>, <c>%список</c>):
/// имя, тип, состав групп и контакты игрока утверждённой заявки.
/// </summary>
/// <remarks>
/// Намеренно не <see cref="CharacterInfo"/> и не EF-граф проекта: директивам хватает нескольких
/// колонок, а раньше ради них грузился весь проект с заявками и игроками (#6351).
/// </remarks>
public record class CharacterLinkEntry(
    CharacterIdentification Id,
    string CharacterName,
    bool IsActive,
    CharacterType CharacterType,
    IReadOnlyCollection<CharacterGroupIdentification> DirectGroupIds,
    PlayerContactsEntry? ApprovedPlayer);

/// <summary>
/// Игрок утверждённой заявки с контактами — то, что печатают <c>%контакты</c> и <c>%список</c>.
/// </summary>
public record class PlayerContactsEntry(
    UserDisplayName DisplayName,
    string Email,
    string? Vk,
    string? Telegram);
