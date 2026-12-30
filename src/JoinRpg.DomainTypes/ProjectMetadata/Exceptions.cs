using JoinRpg.DomainTypes.Interfaces;
using JoinRpg.DomainTypes.ProjectMetadata.Payments;
using JoinRpg.Helpers;

namespace JoinRpg.DomainTypes.ProjectMetadata;

public abstract class JoinRpgProjectException(ProjectIdentification projectId, string message) : JoinRpgBaseException(message)
{
    public ProjectIdentification ProjectId { get; } = projectId;
}

public class ProjectDeactivatedException(ProjectIdentification projectId)
    : JoinRpgProjectException(projectId, "This operation can\'t be performed on deactivated project.");

/// <summary>
/// Проект заблокирован на время восстановления данных (ADR023). Наследник <see cref="ProjectDeactivatedException"/>:
/// всё, что ловит «проект неактивен», ловит и это, а страница ошибки показывает свой текст.
/// </summary>
public class ProjectBlockedException(ProjectIdentification projectId) : ProjectDeactivatedException(projectId);

/// <summary>
/// Проекта с таким идентификатором нет — например, пришли по старой ссылке или бот перебирает номера (#5709).
/// Штатный отказ, а не сбой: портал отвечает 404 и не пишет в лог ошибку.
/// </summary>
public class ProjectNotFoundException(ProjectIdentification projectId)
    : JoinRpgEntityNotFoundException(projectId.Value, "project")
{
    public ProjectIdentification ProjectId { get; } = projectId;
}

/// <summary>
/// У пользователя нет доступа к проекту или нужного права в нём.
/// </summary>
/// <remarks>
/// Пользователя здесь нет намеренно: проверяют не всегда текущего (например, получателя перевода), а страница
/// отказа зависит от того, кто её смотрит, — его берёт тот, кто показывает отказ.
/// </remarks>
public class NoAccessToProjectException(
    ProjectIdentification projectId,
    ProjectName projectName,
    Permission permission = Permission.None)
    : JoinRpgProjectException(projectId, $"No access to project {projectName.Value}. Required access: {permission}")
{
    public NoAccessToProjectException(ProjectInfo project, Permission permission = Permission.None)
        : this(project.ProjectId, project.ProjectName, permission)
    {
    }

    public Permission Permission { get; } = permission;
}

/// <summary>
/// Проект настроен так, что операция невозможна.
/// </summary>
public class JoinRpgProjectMisconfiguredException(ProjectIdentification projectId, string message)
    : JoinRpgProjectException(projectId, message);

/// <summary>
/// Операция недопустима над удалённой (неактивной) сущностью проекта.
/// </summary>
public class ProjectEntityDeactivatedException(IProjectEntityId entityId)
    : JoinRpgProjectException(entityId.ProjectId, $"This operation can't be performed on deactivated entity {entityId}")
{
    public IProjectEntityId EntityId { get; } = entityId;
}

/// <summary>
/// Операция недопустима над сущностью проекта в её текущем статусе.
/// </summary>
public class EntityWrongStatusException(IProjectEntityId entityId)
    : JoinRpgProjectException(entityId.ProjectId, $"This operation can not be performed on entity {entityId} with this status")
{
    public IProjectEntityId EntityId { get; } = entityId;
}

public class MasterHasResponsibleException(ProjectIdentification projectId, UserIdentification userId)
    : JoinRpgProjectException(projectId, "Cannot remove master that has groups attached to it.")
{
    public UserIdentification UserId { get; } = userId;
}

/// <summary>
/// Нельзя снять доступ с последнего мастера, который умеет выдавать права:
/// иначе права в проекте больше никто не сможет выдать.
/// </summary>
public class LastMasterWithGrantRightsException(ProjectIdentification projectId, UserIdentification userId)
    : JoinRpgProjectException(projectId, "Cannot remove the last master that can grant rights.")
{
    public UserIdentification UserId { get; } = userId;
}

/// <summary>
/// Публичная группа осталась бы без единого публичного пути наверх — см.
/// <see cref="PublicGroupPathRule"/>.
/// </summary>
/// <remarks>
/// Сообщение готово к показу пользователю и перечисляет конкретные группы: чинить их всё равно
/// мастеру, а найти их в сетке ролей иначе тяжело.
/// </remarks>
public class PublicGroupWithoutPublicPathException(
    ProjectIdentification projectId,
    IReadOnlyCollection<string> groupNames)
    : JoinRpgProjectException(projectId, BuildMessage(groupNames))
{
    public IReadOnlyCollection<string> GroupNames { get; } = groupNames;

    private static string BuildMessage(IReadOnlyCollection<string> groupNames)
        => "Публичная группа должна лежать хотя бы в одной публичной — иначе снаружи её не видно, "
            + "а персонажи в ней выглядят доступными для заявки. "
            + $"После сохранения публичного пути наверх не останется у групп: {string.Join(", ", groupNames)}.";
}

public class PaymentTypeInfoDeactivatedException(PaymentTypeIdentification paymentTypeIdentification)
    : JoinRpgProjectException(paymentTypeIdentification.ProjectId, $"{paymentTypeIdentification} деактивирован");

/// <summary>
/// Поле нельзя удалить: к нему привязано имя персонажа.
/// </summary>
public class JoinRpgNameFieldDeleteException(ProjectFieldIdentification fieldId)
    : JoinRpgProjectException(fieldId.ProjectId, $"Can't delete field {fieldId}, because character name bound to it")
{
    public ProjectFieldIdentification FieldId { get; } = fieldId;
}

/// <summary>
/// Настройки поля нарушают перекрёстные правила (<see cref="FieldSettingsRules"/>): например,
/// поле, которое игрок может менять, скрыто от него, или поле заявки доступно NPC.
/// </summary>
/// <remarks>
/// Идентификатора поля здесь нет намеренно: при создании поля проверяется черновик, у которого
/// ещё нет настоящего идентификатора, — ссылаться на поле нечем.
/// </remarks>
public class JoinRpgFieldSettingsViolationException(ProjectFieldInfo field, IReadOnlyList<FieldSettingsViolation> violations)
    : JoinRpgProjectException(field.Id.ProjectId, $"Inconsistent settings of field \"{field.Name}\": {string.Join(", ", violations)}")
{
    /// <summary>Все нарушения, не пустой список.</summary>
    public IReadOnlyList<FieldSettingsViolation> Violations { get; } = violations;
}

/// <summary>
/// Попытка добавить вариант значения полю, у которого списка вариантов не бывает (например, текстовому).
/// </summary>
public class FieldHasNoValueListException(ProjectFieldIdentification fieldId, string fieldName)
    : JoinRpgProjectException(fieldId.ProjectId, $"У поля «{fieldName}» не может быть вариантов значений") // TODO[Localize]
{
    public ProjectFieldIdentification FieldId { get; } = fieldId;
}

/// <summary>
/// Специальных полей расписания в проекте не больше одного каждого типа.
/// </summary>
public class JoinFieldScheduleShouldBeUniqueException(ProjectIdentification projectId)
    : JoinRpgProjectException(projectId, "Schedule fields should be unique");

/// <summary>
/// Вариант не принадлежит полю либо не был выбран раньше и при этом неактивен или закрыт для игроков, а выбирает
/// его игрок. Штатно бывает при сохранении устаревшей формы: вариант выключили, закрыли или значение поменяли,
/// пока форма была открыта.
/// </summary>
public class FieldValueInvalidException(ProjectFieldIdentification fieldId, string fieldName, int variantId)
    : JoinRpgBaseException($"Поле «{fieldName}» ({fieldId}): значение {variantId} не является допустимым вариантом")
{
    public ProjectFieldIdentification FieldId { get; } = fieldId;
    public string FieldName { get; } = fieldName;
    public int VariantId { get; } = variantId;
}

/// <summary>
/// Значение поля-ссылки на пользователя (ADR017) не является списком идентификаторов пользователей
/// </summary>
public class FieldUserValueInvalidException(ProjectFieldIdentification fieldId, string value)
    : JoinRpgBaseException($"Поле {fieldId}: значение «{value}» не является ссылкой на пользователя")
{
    public ProjectFieldIdentification FieldId { get; } = fieldId;
    public string Value { get; } = value;
}

/// <summary>
/// Поле-ссылка на пользователя (ADR017 §7) ссылается на пользователя, которого нет на сайте.
/// </summary>
/// <remarks>
/// Проверка существования делается до <c>FieldSaveHelper</c> (он синхронный и не видит
/// репозиториев) — в сервисах, принимающих слой значений.
/// </remarks>
public class FieldUserNotFoundException(ProjectFieldIdentification fieldId, string fieldName, UserIdentification userId)
    : JoinRpgBaseException($"Поле «{fieldName}»: пользователь с идентификатором {userId.Value} не найден")
{
    public ProjectFieldIdentification FieldId { get; } = fieldId;
    public UserIdentification UserId { get; } = userId;
}

/// <summary>
/// В операцию переданы группы, которых нет в проекте: удалены или вовсе из другого проекта.
/// </summary>
public class CharacterGroupsNotFoundException(
    ProjectIdentification projectId,
    IReadOnlyCollection<CharacterGroupIdentification> groupIds)
    : JoinRpgProjectException(projectId, $"Groups {string.Join(", ", groupIds.Select(g => g.CharacterGroupId))} doesn't belong to project")
{
    public IReadOnlyCollection<CharacterGroupIdentification> GroupIds { get; } = groupIds;
}
