using JoinRpg.Data.Interfaces;
using JoinRpg.Portal.Infrastructure.Authorization;
using JoinRpg.Services.Interfaces;
using JoinRpg.Web.ProjectMasterTools.Fields;
using Microsoft.AspNetCore.Mvc;

namespace JoinRpg.Portal.Controllers.WebApi;

[Route("/webapi/project-field-operations/[action]")]
[IgnoreAntiforgeryToken]
[MasterAuthorize] // смотреть настройки полей может любой мастер, а менять — только с правом (на каждом изменяющем методе)
public class ProjectFieldOperationsController(
    IFieldSetupService fieldSetupService,
    IProjectFieldOperationsClient fieldOperationsClient,
    IProjectMetadataRepository projectMetadataRepository) : ControllerBase
{
    [HttpPost]
    [MasterAuthorize(Permission.CanChangeFields)]
    public async Task<ActionResult> CreateTimeSlots([FromQuery] ProjectIdentification projectId, [FromBody] TimeSlotMassAddRequest request)
    {
        if (request.FieldId.ProjectId != projectId)
        {
            return BadRequest();
        }

        await fieldOperationsClient.CreateTimeSlots(request);
        return Ok();
    }

    [HttpPost]
    [MasterAuthorize(Permission.CanChangeFields)]
    public async Task<ActionResult> Delete([FromQuery] ProjectIdentification projectId, [FromBody] ProjectFieldIdentification fieldId)
    {
        if (fieldId.ProjectId != projectId)
        {
            return BadRequest();
        }

        await fieldSetupService.DeleteField(projectId.Value, fieldId.ProjectFieldId);
        return Ok();
    }

    [HttpPost]
    [MasterAuthorize(Permission.CanChangeFields)]
    public async Task<ActionResult> DeleteVariant([FromQuery] ProjectIdentification projectId, [FromBody] ProjectFieldVariantIdentification variantId)
    {
        if (variantId.FieldId.ProjectId != projectId)
        {
            return BadRequest();
        }

        _ = await fieldSetupService.DeleteFieldValueVariant(projectId.Value, variantId.FieldId.ProjectFieldId, variantId.ProjectFieldVariantId);
        return Ok();
    }

    [HttpPost]
    [MasterAuthorize(Permission.CanChangeFields)]
    public async Task<ActionResult> DeleteUnusedVariants([FromQuery] ProjectIdentification projectId, [FromBody] ProjectFieldIdentification fieldId)
    {
        if (fieldId.ProjectId != projectId)
        {
            return BadRequest();
        }

        _ = await fieldSetupService.DeleteUnusedFieldValueVariants(fieldId);
        return Ok();
    }

    [HttpPost]
    [MasterAuthorize(Permission.CanChangeFields)]
    public async Task<ActionResult> SortTimeSlotsByStartTime([FromQuery] ProjectIdentification projectId, [FromBody] ProjectFieldIdentification fieldId)
    {
        if (fieldId.ProjectId != projectId)
        {
            return BadRequest();
        }

        var metadata = await projectMetadataRepository.GetProjectMetadata(projectId);
        if (!metadata.GetFieldById(fieldId).IsTimeSlot)
        {
            return BadRequest();
        }

        await fieldOperationsClient.SortTimeSlotsByStartTime(fieldId);
        return Ok();
    }

    [HttpPost]
    [MasterAuthorize(Permission.CanChangeFields)]
    public async Task<ActionResult> SortVariantsByLabel([FromQuery] ProjectIdentification projectId, [FromBody] ProjectFieldIdentification fieldId)
    {
        if (fieldId.ProjectId != projectId)
        {
            return BadRequest();
        }

        var metadata = await projectMetadataRepository.GetProjectMetadata(projectId);
        if (!metadata.GetFieldById(fieldId).HasValueList)
        {
            return BadRequest();
        }

        await fieldOperationsClient.SortVariantsByLabel(fieldId);
        return Ok();
    }

    [HttpPost]
    [MasterAuthorize(Permission.CanChangeFields)]
    public async Task<ActionResult> CreateVariants([FromQuery] ProjectIdentification projectId, [FromBody] FieldValuesMassAddRequest request)
    {
        if (request.FieldId.ProjectId != projectId)
        {
            return BadRequest();
        }

        var metadata = await projectMetadataRepository.GetProjectMetadata(projectId);
        if (!metadata.GetFieldById(request.FieldId).SupportsMassAdding)
        {
            return BadRequest();
        }

        await fieldOperationsClient.CreateVariants(request);
        return Ok();
    }

    [HttpGet]
    public async Task<ActionResult<ProjectFieldSettingsViewModel>> GetFieldSettings([FromQuery] ProjectIdentification projectId)
        => Ok(await fieldOperationsClient.GetFieldSettings(projectId));

    [HttpPost]
    [MasterAuthorize(Permission.CanChangeFields)]
    public async Task<ActionResult> SaveFieldSettings([FromQuery] ProjectIdentification projectId, [FromBody] ProjectFieldSettingsViewModel model)
    {
        if (model.ProjectId != projectId
            || model.NameField is not null && model.NameField.ProjectId != projectId
            || model.DescriptionField is not null && model.DescriptionField.ProjectId != projectId)
        {
            return BadRequest();
        }

        await fieldOperationsClient.SaveFieldSettings(model);
        return Ok();
    }

    /// <summary>
    /// Форма правки поля. Право — как у прежней MVC-страницы правки: без права менять поля форма не нужна.
    /// </summary>
    [HttpGet]
    [MasterAuthorize(Permission.CanChangeFields)]
    public async Task<ActionResult<ProjectFieldFormViewModel>> GetFieldForEdit([FromQuery] ProjectIdentification projectId, [FromQuery] int projectFieldId)
        => Ok(await fieldOperationsClient.GetFieldForEdit(new ProjectFieldIdentification(projectId, projectFieldId)));

    [HttpPost]
    [MasterAuthorize(Permission.CanChangeFields)]
    public async Task<ActionResult<ProjectFieldIdentification>> CreateField([FromQuery] ProjectIdentification projectId, [FromBody] ProjectFieldFormViewModel? model)
    {
        if (model is null || model.ProjectId != projectId || !model.IsCreating)
        {
            return BadRequest();
        }
        if (!ModelState.IsValid)
        {
            return ValidationErrors();
        }

        return Ok(await fieldOperationsClient.CreateField(model));
    }

    [HttpPost]
    [MasterAuthorize(Permission.CanChangeFields)]
    public async Task<ActionResult> UpdateField([FromQuery] ProjectIdentification projectId, [FromBody] ProjectFieldFormViewModel? model)
    {
        if (model is null || model.ProjectId != projectId || model.FieldId?.ProjectId != projectId)
        {
            return BadRequest();
        }
        if (!ModelState.IsValid)
        {
            return ValidationErrors();
        }

        await fieldOperationsClient.UpdateField(model);
        return Ok();
    }

    // Без [ApiController] невалидная форма доходит до сервиса — отказываем текстом, который форма покажет мастеру.
    private BadRequestObjectResult ValidationErrors()
        => BadRequest(string.Join(" ", ModelState.Values
            .SelectMany(entry => entry.Errors)
            .Select(error => error.ErrorMessage)));
}
