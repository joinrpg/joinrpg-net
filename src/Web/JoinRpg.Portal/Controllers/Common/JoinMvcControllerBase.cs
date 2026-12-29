using System.Data.Entity.Validation;
using JoinRpg.Domain;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.Characters.Claims;
using Microsoft.AspNetCore.Mvc;

namespace JoinRpg.Portal.Controllers.Common;

public abstract class JoinMvcControllerBase : Controller
{

    protected ActionResult ViewIfFound(string? viewName, object? model)
        => model == null ? NotFound() : View(viewName, model);

    protected ActionResult ViewIfFound(object? model)
        => ViewIfFound(null, model);

    protected async Task<ActionResult> ViewIfFound<T>(Task<T> model)
        => ViewIfFound(null, await model);

    protected ActionResult NotModified() => new StatusCodeResult(StatusCodes.Status304NotModified);

    protected void AddModelException(Exception exception)
    {
        var logger = HttpContext.RequestServices.GetRequiredService<ILogger<JoinMvcControllerBase>>();


        switch (exception)
        {
            // Обработка исключения, которое EF6 бросает сам при SaveChanges, если нарушены
            // [Required]/[MaxLength]/[Range] на сущностях. Удаляется вместе с EF6 на шаге
            // переключения ORM (ADR016): в EF Core валидации при сохранении нет вообще.
            case DbEntityValidationException validation:
                var dbValidationErrors = validation.EntityValidationErrors
                    .SelectMany(eve => eve.ValidationErrors).ToList();
                if (dbValidationErrors.Count != 0)
                {
                    foreach (var error in dbValidationErrors)
                    {
                        ModelState.AddModelError("",
                            string.IsNullOrWhiteSpace(error.PropertyName)
                                ? error.ErrorMessage
                                : $"{error.PropertyName}: {error.ErrorMessage}");
                    }

                    return;
                }

                ModelState.AddModelError("", exception.ToString());
                return;
            case JoinValidationException:
                ModelState.AddModelError("", exception.Message);
                return;
            case CharacterFieldRequiredException required:
                var errorMessage = GetErrorMessage(required);
                ModelState.AddModelError("", errorMessage);
                ModelState.AddModelError(Web.Models.FieldValueViewModel.HtmlIdPrefix + required.FieldId.ProjectFieldId, errorMessage);
                return;
            // Форма устарела: вариант выключили или значение поменяли, пока её заполняли (#5891)
            case FieldValueInvalidException invalid:
                var invalidMessage = $"В поле «{invalid.FieldName}» выбран вариант, который больше недоступен (его отключили, удалили или закрыли для игроков), — выберите другой";
                ModelState.AddModelError("", invalidMessage);
                ModelState.AddModelError(Web.Models.FieldValueViewModel.HtmlIdPrefix + invalid.FieldId.ProjectFieldId, invalidMessage);
                return;
            case FieldReadOnlyException readOnly:
                var readOnlyMessage = $"Поле «{readOnly.FieldName}» только для чтения, его значение не меняет даже мастер. Обновите страницу или временно выберите другой вариант настройки «Кто может менять» у этого поля";
                ModelState.AddModelError("", readOnlyMessage);
                ModelState.AddModelError(Web.Models.FieldValueViewModel.HtmlIdPrefix + readOnly.FieldId.ProjectFieldId, readOnlyMessage);
                return;
            case FieldNotAvailableException notAvailable:
                var notAvailableMessage = notAvailable.FieldName is null
                    ? "Одно из заполненных полей недоступно — обновите страницу и заполните поля заново"
                    : $"Поле «{notAvailable.FieldName}» недоступно этому персонажу: проверьте его тип, группы и значения полей, от которых зависят группы";
                ModelState.AddModelError("", notAvailableMessage);
                ModelState.AddModelError(Web.Models.FieldValueViewModel.HtmlIdPrefix + notAvailable.FieldId.ProjectFieldId, notAvailableMessage);
                return;
            case FieldRequiredException required:
                var errorMessage1 = GetErrorMessage(required);
                ModelState.AddModelError("", errorMessage1);
                ModelState.AddModelError(required.FieldName, errorMessage1);
                return;
            case ClaimWrongStatusException _:
            case ProjectDeactivatedException _:
            case ClaimAlreadyPresentException _:
            case ClaimTargetIsNotAcceptingClaims _:
            case InsufficientContactsException _:
            // Сообщение собирается в самом исключении: оно перечисляет конкретные группы.
            case PublicGroupWithoutPublicPathException _:
                ModelState.AddModelError("", exception.Message);
                return;
            case MasterHasResponsibleException _:
                ModelState.AddModelError("",
                    "Нельзя снять доступ мастеру, за которым числятся заявки или группы, — выберите нового ответственного мастера");
                return;
            case LastMasterWithGrantRightsException _:
                ModelState.AddModelError("",
                    "Нельзя снять доступ с последнего мастера, который может выдавать права, — иначе их больше никто не сможет выдать");
                return;
            case JoinRpgSlotLimitedException _:
                ModelState.AddModelError("", "Не удалось принять заявку: свободные места на эту роль закончились");
                return;
            case CharacterTypeChangeWithActiveClaimsException _:
                ModelState.AddModelError("", "Нельзя менять тип персонажа, пока на него есть активные заявки");
                return;
            case DefaultTemplateMustAcceptClaimsException _:
                ModelState.AddModelError("", "Это шаблон по умолчанию: на него игроки подают заявку в проект, закрыть его для заявок нельзя. Шаблон по умолчанию можно поменять в настройках проекта");
                return;
            case CharacterGroupsNotFoundException notFound:
                ModelState.AddModelError("",
                    $"Группы не найдены в проекте (возможно, удалены): {string.Join(", ", notFound.GroupIds.Select(g => g.CharacterGroupId))}");
                return;
            case OnlyOneApprovedClaimException _:
                ModelState.AddModelError("", "Действие невозможно: у игрока уже есть принятая заявка на другого персонажа, а в этом проекте можно играть только одного");
                return;
            default:

                logger.LogError(exception, "Исключение при обработке запроса");
                ModelState.AddModelError("", $"Неожиданная ошибка, обратитесь в техподдержку: {HttpContext.TraceIdentifier}, {exception.Message}");

                break;
        }
    }

    private static string GetErrorMessage(FieldRequiredException required) => $"{required.FieldName} — обязательное поле";
}
