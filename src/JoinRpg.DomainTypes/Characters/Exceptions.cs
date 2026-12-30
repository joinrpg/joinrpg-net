using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Helpers;

namespace JoinRpg.DomainTypes.Characters;

/// <summary>
/// Свободные места в шаблоне (слоте) закончились: создать из него ещё одного персонажа нельзя.
/// </summary>
public class JoinRpgSlotLimitedException(CharacterIdentification characterId)
    : JoinRpgProjectException(characterId.ProjectId, $"Couldn't add more characters because slot {characterId} is full")
{
    public CharacterIdentification CharacterId { get; } = characterId;
}

/// <summary>
/// Персонажа нельзя удалить, потому что на него есть активные заявки.
/// </summary>
public class CharacterHasActiveClaimsException(CharacterIdentification characterId)
    : JoinRpgProjectException(characterId.ProjectId, $"Character {characterId} can't be deleted, because it has active claims")
{
    public CharacterIdentification CharacterId { get; } = characterId;
}

/// <summary>
/// Персонажа нельзя удалить, потому что он выбран шаблоном для новых персонажей проекта.
/// </summary>
public class DefaultTemplateCharacterCannotBeDeletedException(CharacterIdentification characterId)
    : JoinRpgProjectException(characterId.ProjectId, $"Character {characterId} can't be deleted, because it is the default template character of the project")
{
    public CharacterIdentification CharacterId { get; } = characterId;
}

/// <summary>
/// Шаблон по умолчанию должен принимать заявки игроков: на него ведёт «Подать заявку в проект» (#3303).
/// </summary>
public class DefaultTemplateMustAcceptClaimsException(CharacterIdentification characterId)
    : JoinRpgProjectException(characterId.ProjectId, $"Character {characterId} is the default template of the project and must accept claims from players")
{
    public CharacterIdentification CharacterId { get; } = characterId;
}

/// <summary>
/// В операцию передана спецгруппа там, где допустимы только обычные группы:
/// спецгруппы проставляются автоматически по значениям полей, вручную их указывать нельзя.
/// </summary>
public class SpecialCharacterGroupNotAllowedException(CharacterGroupIdentification groupId)
    : JoinRpgProjectException(groupId.ProjectId, $"Special group {groupId} can't be used here, special groups are maintained automatically")
{
    public CharacterGroupIdentification GroupId { get; } = groupId;
}

/// <summary>
/// Тип персонажа нельзя менять, пока на него есть активные заявки:
/// см. <see cref="CharacterInfo.EnsureCanChangeTypeTo"/>.
/// </summary>
public class CharacterTypeChangeWithActiveClaimsException(CharacterIdentification characterId)
    : JoinRpgProjectException(characterId.ProjectId, $"Can't change type of character {characterId}, because it has active claims")
{
    public CharacterIdentification CharacterId { get; } = characterId;
}

public class CharacterFieldRequiredException(string fieldName, ProjectFieldIdentification fieldId, CharacterIdentification characterId)
    : FieldRequiredException(fieldName, $"Проблема при сохранении персонажа {characterId}: поле \"{fieldName}\"{fieldId} обязательно, но не заполнено.")
{
    public ProjectFieldIdentification FieldId { get; } = fieldId;
    public CharacterIdentification CharacterId { get; } = characterId;
}

public class FieldCannotHaveValueException(string fieldName) : JoinRpgBaseException($"Поле \"{fieldName}\" не может иметь значение")
{
    public string FieldName { get; } = fieldName;
}

/// <summary>
/// Попытка заполнить поле, недоступное персонажу: оно удалено, не для его типа или ограничено группами, в которые он не
/// входит. Штатно бывает, если в одной форме заполнили поле и убрали персонажа из группы, которая его открывает.
/// </summary>
/// <param name="fieldId">Поле, которое пытались заполнить.</param>
/// <param name="fieldName">Название поля; <c>null</c>, если сохраняет не мастер — ему название раскрывать нельзя.</param>
public class FieldNotAvailableException(ProjectFieldIdentification fieldId, string? fieldName)
    // TODO[Localize]
    : JoinRpgBaseException(fieldName is null
        ? $"Поле {fieldId} недоступно"
        : $"Поле «{fieldName}» ({fieldId}) недоступно этому персонажу: оно удалено, не подходит по типу персонажа или по его группам")
{
    public ProjectFieldIdentification FieldId { get; } = fieldId;
    public string? FieldName { get; } = fieldName;
}

/// <summary>
/// Попытка заполнить поле заявки у персонажа, на которого не принята заявка: записать значение некуда. Бывает только у
/// мастера — игрок сохраняет поля через свою заявку, поэтому название поля здесь не секрет.
/// </summary>
public class ClaimFieldWithoutApprovedClaimException(ProjectFieldIdentification fieldId, string fieldName)
    // TODO[Localize]
    : JoinValidationException($"Поле «{fieldName}» ({fieldId}) — поле заявки: заполнить его можно, только когда на персонажа принята заявка")
{
    public ProjectFieldIdentification FieldId { get; } = fieldId;
}
