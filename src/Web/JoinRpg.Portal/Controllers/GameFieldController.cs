using JoinRpg.Data.Interfaces;
using JoinRpg.Portal.Controllers.Common;
using JoinRpg.Portal.Infrastructure.Authorization;
using JoinRpg.Services.Interfaces;
using JoinRpg.Web.Models;
using JoinRpg.Web.ProjectCommon;
using JoinRpg.WebPortal.Managers;
using JoinRpg.WebPortal.Models.FieldSetup;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace JoinRpg.Portal.Controllers;

/// <remarks>
/// Создание и правка самого поля — Razor-страницы <c>GamePages/FieldCreate</c> и <c>GamePages/FieldEdit</c>
/// на прежних адресах <c>{ProjectId}/fields/create</c> и <c>{ProjectId}/fields/edit</c>.
/// </remarks>
[Authorize]
[Route("{ProjectId}/fields/[action]")]
public class GameFieldController(
    IFieldSetupService fieldSetupService,
    FieldSetupManager manager,
    IProjectMetadataRepository projectMetadataRepository,
    IProjectFieldUriLocator fieldUriLocator
        ) : JoinControllerGameBase
{
    public FieldSetupManager Manager { get; } = manager;

    /// <summary>Назад к списку значений — на страницу правки поля.</summary>
    private RedirectResult ReturnToField(ProjectFieldIdentification projectFieldId)
        => Redirect(fieldUriLocator.GetEditUri(projectFieldId).ToString());

    /// <summary>Форму нового значения открыли по прямой ссылке для поля, у которого вариантов не бывает.</summary>
    private ViewResult NoValueListError(ProjectFieldInfo field)
        => View("Error", new ErrorViewModel
        {
            Title = "Новое значение поля",
            Message = $"К полю «{field.Name}» нельзя добавить вариант значения",
            Description = "Варианты бывают только у полей, где значение выбирают из списка.",
            ReturnLink = fieldUriLocator.GetEditUri(field.Id).ToString(),
            ReturnText = "Вернуться к полю",
        });

    [HttpGet("/{ProjectId}/fields/")]
    [MasterAuthorize]
    public async Task<ActionResult> Index(ProjectIdentification projectId)
    {
        var model = await Manager.GetActiveAsync();
        return ViewIfFound(model);
    }

    [HttpGet("/{ProjectId}/fields/archive")]
    [MasterAuthorize]
    public async Task<ActionResult> DeletedList(ProjectIdentification projectId)
    {
        var model = await Manager.GetInActiveAsync();
        return ViewIfFound("Index", model);
    }

    /// <summary>Настройки полей переехали панелью на страницу настроек проекта — старые ссылки ведём туда.</summary>
    [HttpGet]
    [MasterAuthorize]
    public ActionResult Settings(ProjectIdentification projectId)
        => RedirectToAction("Edit", "Game", new { projectId = projectId.Value }, "settings-fields");

    [HttpGet]
    [MasterAuthorize(Permission.CanChangeFields)]
    public async Task<ActionResult> CreateValue(int projectId, int projectFieldId)
    {
        var id = new ProjectFieldIdentification(new(projectId), projectFieldId);
        var metadata = await projectMetadataRepository.GetProjectMetadata(id.ProjectId);
        var field = metadata.GetFieldById(id);
        if (!field.HasValueList)
        {
            return NoValueListError(field);
        }
        return View(new GameFieldDropdownValueCreateViewModel(field));
    }

    [HttpPost, ValidateAntiForgeryToken]
    [MasterAuthorize(Permission.CanChangeFields)]
    public async Task<ActionResult> CreateValue(GameFieldDropdownValueCreateViewModel viewModel)
    {
        try
        {
            var id = new ProjectFieldIdentification(new(viewModel.ProjectId), viewModel.ProjectFieldId);
            var metadata = await projectMetadataRepository.GetProjectMetadata(id.ProjectId);
            var field = metadata.GetFieldById(id);
            if (!field.HasValueList)
            {
                return NoValueListError(field);
            }
            viewModel.FillNotEditable(field);

            if (!TryGetTimeSlotOptions(viewModel, field, out var timeSlotOptions))
            {
                return View(viewModel);
            }

            await
                fieldSetupService.CreateFieldValueVariant(
                    new CreateFieldValueVariantRequest(
                        id,
                        viewModel.Label ?? "",
                        viewModel.Description,
                        viewModel.MasterDescription,
                        viewModel.ProgrammaticValue,
                        viewModel.Price,
                        viewModel.PlayerSelectable,
                        timeSlotOptions));

            return ReturnToField(id);
        }
        catch (Exception ex)
        {
            AddModelException(ex);
            return View(viewModel);
        }
    }

    [HttpGet]
    [MasterAuthorize(Permission.CanChangeFields)]
    public async Task<ActionResult> EditValue(int projectId, int projectFieldId, int valueId)
    {
        var id = new ProjectFieldIdentification(new(projectId), projectFieldId);
        var metadata = await projectMetadataRepository.GetProjectMetadata(id.ProjectId);

        var field = metadata.GetFieldById(id);
        var variant = field.Variants.SingleOrDefault(v => v.Id.ProjectFieldVariantId == valueId);
        if (variant == null)
        {
            return NotFound();
        }
        return View(new GameFieldDropdownValueEditViewModel(field, variant));
    }

    [HttpPost, ValidateAntiForgeryToken]
    [MasterAuthorize(Permission.CanChangeFields)]
    public async Task<ActionResult> EditValue(GameFieldDropdownValueEditViewModel viewModel)
    {
        try
        {
            var id = new ProjectFieldIdentification(new(viewModel.ProjectId), viewModel.ProjectFieldId);
            var metadata = await projectMetadataRepository.GetProjectMetadata(id.ProjectId);
            var field = metadata.GetFieldById(id);
            viewModel.FillNotEditable(field);

            if (!TryGetTimeSlotOptions(viewModel, field, out var timeSlotOptions))
            {
                return View(viewModel);
            }

            await fieldSetupService.UpdateFieldValueVariant(new UpdateFieldValueVariantRequest(
                id,
                viewModel.ProjectFieldDropdownValueId,
                viewModel.Label ?? "",
                viewModel.Description,
                viewModel.MasterDescription,
                viewModel.ProgrammaticValue,
                viewModel.Price,
                viewModel.PlayerSelectable,
                timeSlotOptions
                ));

            return ReturnToField(id);
        }
        catch (Exception ex)
        {
            AddModelException(ex);
            return View(viewModel);
        }
    }

    /// <summary>
    /// Параметры таймслота из формы значения; false — начало или длина не заданы либо вне допустимых
    /// границ, ошибки уже в ModelState
    /// </summary>
    private bool TryGetTimeSlotOptions(GameFieldDropdownValueViewModelBase viewModel, ProjectFieldInfo field, out TimeSlotOptions? options)
    {
        options = viewModel.GetTimeSlotRequest(field.IsTimeSlot);
        if (options is null)
        {
            return true;
        }
        // Пустое или нераспознанное значение привязка оставляет значение по умолчанию со своей ошибкой на английском
        var startValid = !HasModelError(nameof(viewModel.TimeSlotStartTime)) && options.HasValidStartTime;
        if (!startValid)
        {
            ReplaceModelError(nameof(viewModel.TimeSlotStartTime), "Укажите начало тайм-слота с 2000 по 2099 год");
        }
        var lengthValid = !HasModelError(nameof(viewModel.TimeSlotInMinutes)) && options.HasValidLength;
        if (!lengthValid)
        {
            ReplaceModelError(nameof(viewModel.TimeSlotInMinutes), "Длина тайм-слота должна быть больше нуля");
        }
        return startValid && lengthValid;
    }

    private bool HasModelError(string key) => ModelState.GetFieldValidationState(key) == ModelValidationState.Invalid;

    /// <summary>
    /// Заменить ошибки поля своей, сохранив введённое значение для перерисовки формы
    /// </summary>
    private void ReplaceModelError(string key, string message)
    {
        ModelState[key]?.Errors.Clear();
        ModelState.AddModelError(key, message);
    }
}
