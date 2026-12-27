using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DomainTypes;
using JoinRpg.Web.ProjectCommon;
using JoinRpg.XGameApi.Contract;

namespace JoinRpg.Mcp;

/// <summary>
/// Персонаж в ответе <c>get_characters</c>, <c>create_character</c> и <c>update_character_fields</c>.
/// </summary>
/// <remarks>
/// Отдельный тип, а не <see cref="CharacterInfo"/> из x-game-api: внешним игровым системам нужны контакты
/// и ФИО игрока, а LLM-клиентам их отдавать нельзя (#6664), и id здесь строковые (ADR036). Новое поле контракта
/// x-game-api не попадает сюда само — его надо добавить явно, убедившись, что это не персональные данные.
/// Состав держит тест <c>McpPersonalDataTests</c>.
/// </remarks>
public sealed class McpCharacterInfo
{
    public required CharacterIdentification CharacterId { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public required bool IsActive { get; init; }

    public required bool InGame { get; init; }

    public required CharacterBusyStatus BusyStatus { get; init; }

    /// <summary>Группы, в которые персонаж входит непосредственно.</summary>
    public required McpGroupHeader[] Groups { get; init; }

    /// <summary>Все группы персонажа, включая родительские.</summary>
    public required McpGroupHeader[] AllGroups { get; init; }

    public required McpFieldValueInfo[] Fields { get; init; }

    public required string CharacterName { get; init; }

    public required string? CharacterDescription { get; init; }

    /// <summary>Заполнено, только если у персонажа есть утверждённая заявка.</summary>
    public required McpPlayerInfo? PlayerInfo { get; init; }

    /// <summary>Все заявки на персонажа, в том числе отклонённые и отозванные.</summary>
    public required McpCharacterClaim[] Claims { get; init; }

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
        CharacterInfo character,
        CharacterIdentification characterId,
        IReadOnlyCollection<ProjectFieldInfo> projectFields,
        ICharacterUriLocator uriLocator) => new()
        {
            CharacterType = character.CharacterType,
            CharacterVisibility = character.CharacterVisibility,
            IsHot = character.IsHot,
            IsAcceptingClaims = character.IsAcceptingClaims,
            SlotLimit = character.SlotLimit,
            SlotName = character.SlotName,
            DetailsUrl = uriLocator.GetDetailsUri(characterId).AbsoluteUri,
            EditUrl = uriLocator.GetEditUri(characterId).AbsoluteUri,
            CharacterId = characterId,
            UpdatedAt = character.UpdatedAt,
            IsActive = character.IsActive,
            InGame = character.InGame,
            BusyStatus = character.BusyStatus,
            Groups = McpGroupHeader.FromAll(characterId.ProjectId, character.Groups),
            AllGroups = McpGroupHeader.FromAll(characterId.ProjectId, character.AllGroups),
            Fields = McpFieldValueInfo.FromAll(characterId.ProjectId, projectFields, character.Fields),
            CharacterName = character.CharacterName,
            CharacterDescription = character.CharacterDescription,
            PlayerInfo = character.PlayerInfo is { } player
                ? new McpPlayerInfo
                {
                    PlayerUserId = new UserIdentification(player.PlayerUserId),
                    PlayerDisplayName = player.PlayerDisplayName,
                    PaidInFull = player.PaidInFull,
                }
                : null,
            Claims = [.. character.Claims.Select(claim => new McpCharacterClaim
            {
                ClaimId = new ClaimIdentification(characterId.ProjectId, claim.ClaimId),
                Status = claim.Status,
                CommentDiscussionId = new ProjectDiscussionIdentification(characterId.ProjectId, claim.CommentDiscussionId),
            })],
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
    public required UserIdentification PlayerUserId { get; init; }

    public required string PlayerDisplayName { get; init; }

    public required bool PaidInFull { get; init; }
}

/// <summary>Заявка в карточке персонажа; подробности — в <c>get_claims</c>.</summary>
public sealed class McpCharacterClaim
{
    public required ClaimIdentification ClaimId { get; init; }

    public required ClaimStatusEnum Status { get; init; }

    public required ProjectDiscussionIdentification CommentDiscussionId { get; init; }
}

/// <summary>Персонаж в ответе <c>list_characters</c>.</summary>
public sealed class McpCharacterListItem
{
    public required CharacterIdentification CharacterId { get; init; }

    public required string CharacterName { get; init; }

    public required bool IsActive { get; init; }
}

/// <summary>Персонаж в ответе <c>search_characters</c>.</summary>
public sealed class McpCharacterSearchResult
{
    public required CharacterIdentification CharacterId { get; init; }

    public required string CharacterName { get; init; }

    public required bool IsPerfectMatch { get; init; }
}
