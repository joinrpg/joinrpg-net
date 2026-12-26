using JoinRpg.DomainTypes;
using JoinRpg.Web.ProjectCommon;
using JoinRpg.XGameApi.Contract;

namespace JoinRpg.Mcp;

/// <summary>
/// Персонаж в ответе <c>get_characters</c>, <c>create_character</c> и <c>update_character_fields</c>.
/// </summary>
/// <remarks>
/// Отдельный тип, а не <see cref="CharacterInfo"/> из x-game-api: внешним игровым системам нужны контакты
/// и ФИО игрока, а LLM-клиентам их отдавать нельзя (#6664). Новое поле контракта x-game-api не попадает
/// сюда само — его надо добавить явно, убедившись, что это не персональные данные.
/// Вложенные <see cref="GroupHeader"/>, <see cref="FieldValue"/> и <see cref="CharacterClaimHeader"/> общие
/// с x-game-api, их состав держит тест <c>McpPersonalDataTests</c>.
/// </remarks>
public sealed class McpCharacterInfo
{
    public required int CharacterId { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public required bool IsActive { get; init; }

    public required bool InGame { get; init; }

    public required CharacterBusyStatus BusyStatus { get; init; }

    /// <summary>Группы, в которые персонаж входит непосредственно.</summary>
    public required GroupHeader[] Groups { get; init; }

    /// <summary>Все группы персонажа, включая родительские.</summary>
    public required GroupHeader[] AllGroups { get; init; }

    public required FieldValue[] Fields { get; init; }

    public required string CharacterName { get; init; }

    public required string? CharacterDescription { get; init; }

    /// <summary>Заполнено, только если у персонажа есть утверждённая заявка.</summary>
    public required McpPlayerInfo? PlayerInfo { get; init; }

    /// <summary>Все заявки на персонажа, в том числе отклонённые и отозванные.</summary>
    public required CharacterClaimHeader[] Claims { get; init; }

    public required CharacterTypeApi CharacterType { get; init; }

    public required CharacterVisibilityApi CharacterVisibility { get; init; }

    public required bool IsHot { get; init; }

    /// <summary>Настройка персонажа: сама по себе она не значит, что заявку сейчас можно подать.</summary>
    public required bool IsAcceptingClaims { get; init; }

    /// <summary>Сколько персонажей ещё можно создать из шаблона; <c>null</c> — без ограничений или это не шаблон.</summary>
    public required int? SlotLimit { get; init; }

    public required string? SlotName { get; init; }

    /// <summary>Страница персонажа на сайте.</summary>
    public required string DetailsUrl { get; init; }

    /// <summary>Страница правки персонажа на сайте, для мастера.</summary>
    public required string EditUrl { get; init; }

    internal static McpCharacterInfo From(
        CharacterInfo character, CharacterIdentification characterId, ICharacterUriLocator uriLocator) => new()
        {
            CharacterType = character.CharacterType,
            CharacterVisibility = character.CharacterVisibility,
            IsHot = character.IsHot,
            IsAcceptingClaims = character.IsAcceptingClaims,
            SlotLimit = character.SlotLimit,
            SlotName = character.SlotName,
            DetailsUrl = uriLocator.GetDetailsUri(characterId).AbsoluteUri,
            EditUrl = uriLocator.GetEditUri(characterId).AbsoluteUri,
            CharacterId = character.CharacterId,
            UpdatedAt = character.UpdatedAt,
            IsActive = character.IsActive,
            InGame = character.InGame,
            BusyStatus = character.BusyStatus,
            Groups = character.Groups,
            AllGroups = character.AllGroups,
            Fields = character.Fields,
            CharacterName = character.CharacterName,
            CharacterDescription = character.CharacterDescription,
            PlayerInfo = character.PlayerInfo is { } player
            ? new McpPlayerInfo
            {
                PlayerUserId = player.PlayerUserId,
                PlayerDisplayName = player.PlayerDisplayName,
                PaidInFull = player.PaidInFull,
            }
            : null,
            Claims = character.Claims,
        };
}

/// <summary>
/// Игрок персонажа — без контактов и отдельных полей ФИО, см. <see cref="McpCharacterInfo"/>.
/// </summary>
/// <remarks>
/// Если игрок не задал ник, в <see cref="PlayerDisplayName"/> окажется ФИО, а без него — часть email
/// до «@». Это принято осознанно: так игрок подписан и на сайте.
/// </remarks>
public sealed class McpPlayerInfo
{
    public required int PlayerUserId { get; init; }

    public required string PlayerDisplayName { get; init; }

    public required bool PaidInFull { get; init; }
}
