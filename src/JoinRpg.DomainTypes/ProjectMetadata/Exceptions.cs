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
/// Попытка изменить поле «только для чтения» (<see cref="ProjectFieldEditAccess.ReadOnly"/>, ADR037 §2). Бывает только
/// у мастера: игроку отказывают в доступе без названия поля. Штатно случается, если поле закрыли, пока форма была
/// открыта, или если внешняя программа шлёт новое значение.
/// </summary>
public class FieldReadOnlyException(ProjectFieldIdentification fieldId, string fieldName)
    // TODO[Localize]
    : JoinRpgBaseException($"Поле «{fieldName}» ({fieldId}) только для чтения: его значение не может изменить никто, даже мастер. "
        + "Чтобы исправить значение, временно выберите другой вариант настройки «Кто может менять» у этого поля")
{
    public ProjectFieldIdentification FieldId { get; } = fieldId;
    public string FieldName { get; } = fieldName;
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
