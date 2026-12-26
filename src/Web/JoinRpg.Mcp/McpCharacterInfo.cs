using JoinRpg.XGameApi.Contract;

namespace JoinRpg.Mcp;

/// <summary>
/// Персонаж в ответе <c>get_characters</c>.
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

    internal static McpCharacterInfo From(CharacterInfo character) => new()
    {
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
