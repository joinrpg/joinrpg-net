using JoinRpg.DomainTypes.Interfaces;
using JoinRpg.Helpers;

namespace JoinRpg.Domain;

public class PlayerOnlyException(ClaimIdentification claimId, int? currentUserId)
    : JoinRpgProjectException(claimId.ProjectId, $"Нет доступа к заявке {claimId}, потому что ее отправил не UserId={currentUserId}")
{
    public ClaimIdentification ClaimId { get; } = claimId;
}

public abstract class JoinRpgProjectEntityException : JoinRpgProjectException
{
    public IProjectEntityWithId Entity { get; set; }
    protected JoinRpgProjectEntityException(IProjectEntityWithId entity, string message)
        : base(entity.ProjectIdentification, message)
    {
        Entity = entity;
    }
}

public class JoinRpgSlotLimitedException : JoinRpgProjectEntityException
{
    public JoinRpgSlotLimitedException(Character entity) : base(entity, "Couldn't add more characters because slot is full")
    {

    }
}

public class JoinRpgCharacterBrokenStateException : JoinRpgProjectEntityException
{
    public JoinRpgCharacterBrokenStateException(Character entity, string message) : base(entity, message)
    {

    }
}

public class JoinRpgNameFieldDeleteException : JoinRpgProjectEntityException
{
    public JoinRpgNameFieldDeleteException(ProjectField field)
    : base(field, "Can't delete field, because character name bound to it")
    {

    }
}

/// <summary>
/// Поле, привязанное к имени персонажа, обязано быть публичным (#965): имя показывается
/// всем посетителям (поиск, сетки ролей, расписание), непубличное поле-имя — противоречие.
/// </summary>
public class JoinRpgNameFieldShouldBePublicException : JoinRpgProjectEntityException
{
    public JoinRpgNameFieldShouldBePublicException(ProjectField field)
    : base(field, "Поле, привязанное к имени персонажа, должно быть публичным (видно всем)") // TODO[Localize]
    {

    }
}

/// <summary>
/// Настройки поля нарушают перекрёстные правила (<see cref="FieldSettingsRules"/>): например,
/// поле, которое игрок может менять, скрыто от него, или поле заявки доступно NPC.
/// </summary>
/// <remarks>
/// Не <see cref="JoinRpgProjectEntityException"/>: при создании поля проверяется черновик, у которого
/// ещё нет настоящего идентификатора, — ссылаться на сущность нечем.
/// </remarks>
public class JoinRpgFieldSettingsViolationException : JoinRpgProjectException
{
    /// <summary>Все нарушения, не пустой список.</summary>
    public IReadOnlyList<FieldSettingsViolation> Violations { get; }

    public JoinRpgFieldSettingsViolationException(ProjectFieldInfo field, IReadOnlyList<FieldSettingsViolation> violations)
    : base(field.Id.ProjectId, $"Inconsistent settings of field \"{field.Name}\": {string.Join(", ", violations)}")
    {
        Violations = violations;
    }
}

/// <summary>
/// Попытка добавить вариант значения полю, у которого списка вариантов не бывает (например, текстовому).
/// </summary>
public class FieldHasNoValueListException(ProjectField field)
    : JoinRpgProjectEntityException(field, $"У поля «{field.FieldName}» не может быть вариантов значений"); // TODO[Localize]

public class JoinFieldScheduleShouldBeUniqueException : JoinRpgProjectEntityException
{
    public JoinFieldScheduleShouldBeUniqueException(Project project)
    : base(project, "Schedule fields should be unique")
    {

    }
}

public class CannotPerformOperationInFuture : JoinRpgBaseException
{
    public CannotPerformOperationInFuture() : base("Cannot perform operation in future")
    {
    }
}

public class CannotPerformOperationInPast : JoinRpgBaseException
{
    public CannotPerformOperationInPast() : base("Cannot perform operation in past")
    {
    }
}

public class PreferentialFeeNotEnabled : JoinRpgBaseException
{
    public PreferentialFeeNotEnabled() : base("Preferential fee not enabled")
    {
    }
}

public class PaymentException(Project project, string message) : JoinRpgProjectException(new ProjectIdentification(project.ProjectId), message)
{
}

public class OnlinePaymentUnexpectedStateException : PaymentException
{
    public FinanceOperation FinanceOperation { get; }

    public FinanceOperationState DesiredState { get; }

    public OnlinePaymentUnexpectedStateException(
        FinanceOperation financeOperation,
        FinanceOperationState desiredState)
        : base(
            financeOperation.Project,
            $"Unexpected finance operation {financeOperation.CommentId} state. {desiredState} expected, but {financeOperation.State} found")
    {
        FinanceOperation = financeOperation;
        DesiredState = desiredState;
    }
}

public class OnlinePaymentsNotAvailableException : PaymentException
{
    public OnlinePaymentsNotAvailableException(Project project)
        : base(project, $"Online payments are not available for project {project.ProjectName}")
    { }
}

public class PaymentMethodNotAllowedForRecurrentPaymentsException : PaymentException
{
    public PaymentMethodNotAllowedForRecurrentPaymentsException(Project project, object paymentMethod)
        : base(project, $"It is not possible to use payment method {paymentMethod} to start recurrent payments for project {project.ProjectName}")
    { }
}

public class ProjectEntityDeactivatedException : JoinRpgProjectEntityException
{
    public ProjectEntityDeactivatedException(IProjectEntity entity) : base(entity, $"This operation can't be performed on deactivated entity")
    {

    }
}

public class EntityWrongStatusException : JoinRpgProjectEntityException
{
    public EntityWrongStatusException(IProjectEntity entity)
        : base(entity, $"This operation can not be performed on entity with this status")
    {
    }
}

public class NoAccessToProjectException : JoinRpgProjectException
{

    public Permission Permission = Permission.None;
    public int? UserId { get; }

    [Obsolete("Use ctor that accepts ProjectInfo")]
    public NoAccessToProjectException(Project project, int? userId, Permission permission = Permission.None)
      : base(new ProjectIdentification(project.ProjectId), $"No access to project {project.ProjectName} for user {userId}. Required access: {permission}")
    {
        UserId = userId;
        Permission = permission;
    }

    public NoAccessToProjectException(ProjectInfo project, int? userId, Permission permission = Permission.None)
       : base(project.ProjectId, $"No access to project {project.ProjectName} for user {userId}")
    {
        UserId = userId;
        Permission = permission;
    }

    [Obsolete("Use ctor that accepts ProjectInfo")]
    public NoAccessToProjectException(IProjectEntity entity, int? userId)
  : base(new ProjectIdentification(entity.ProjectId), $"No access to entity of {entity.Project.ProjectName} for user {userId}") => UserId = userId;
}

public class CharacterFieldRequiredException(string fieldName, ProjectFieldIdentification fieldId, CharacterIdentification characterId)
    : FieldRequiredException(fieldName, $"Проблема при сохранении персонажа {characterId}: поле \"{fieldName}\"{fieldId} обязательно, но не заполнено.")
{
    public ProjectFieldIdentification FieldId { get; } = fieldId;
    public CharacterIdentification CharacterId { get; } = characterId;
}

public class ValueAlreadySetException : JoinRpgBaseException
{
    public ValueAlreadySetException(string message) : base(message)
    {
    }
}

public class JoinRpgConcealCommentException : JoinRpgBaseException
{
    public JoinRpgConcealCommentException(string message = "Current user doesn't have permission to conceal this comment") : base(message)
    {
    }
}
/// <summary>
/// Комментарий, на который отвечают, не найден в этой дискуссии: устаревшая страница или ошибочный id.
/// Отвечать в корень вместо него нельзя — ответ повис бы не под тем комментарием.
/// </summary>
public class ParentCommentNotFoundException(int parentCommentId) : JoinRpgEntityNotFoundException(parentCommentId, "Comment")
{
    public int ParentCommentId { get; } = parentCommentId;
}

/// <summary>
/// Ответ на скрытый от игрока комментарий просят сделать видимым игроку (ADR026 §5): игрок увидел бы
/// ответ на то, чего сам не видит. Отказ, а не молчаливое скрытие ответа.
/// </summary>
public class VisibleReplyToHiddenCommentException(int parentCommentId)
    : JoinRpgBaseException($"Reply to comment {parentCommentId} hidden from player can't be visible to player")
{
    public int ParentCommentId { get; } = parentCommentId;
}

public class JoinRpgAccountOperationFailedException(string message) : JoinRpgBaseException(message) { }

public class JoinRpgProjectMisconfiguredException(ProjectIdentification projectId, string message) : JoinRpgProjectException(projectId, message);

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

