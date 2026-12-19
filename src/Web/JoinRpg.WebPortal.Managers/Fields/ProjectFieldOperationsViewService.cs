using JoinRpg.Data.Interfaces;
using JoinRpg.Domain;
using JoinRpg.Interfaces;
using JoinRpg.Services.Interfaces;
using JoinRpg.Web.ProjectCommon.Fields;
using JoinRpg.Web.ProjectMasterTools.Fields;

namespace JoinRpg.WebPortal.Managers.Fields;

internal class ProjectFieldOperationsViewService(
    IFieldSetupService fieldSetupService,
    IProjectMetadataRepository projectMetadataRepository,
    ICurrentUserAccessor currentUserAccessor) : IProjectFieldOperationsClient
{
    public async Task Delete(ProjectFieldIdentification fieldId)
        => await fieldSetupService.DeleteField(fieldId.ProjectId.Value, fieldId.ProjectFieldId);

    public async Task DeleteVariant(ProjectFieldVariantIdentification variantId)
        => _ = await fieldSetupService.DeleteFieldValueVariant(
            variantId.FieldId.ProjectId.Value,
            variantId.FieldId.ProjectFieldId,
            variantId.ProjectFieldVariantId);

    public async Task DeleteUnusedVariants(ProjectFieldIdentification fieldId)
        => _ = await fieldSetupService.DeleteUnusedFieldValueVariants(fieldId);

    public async Task CreateTimeSlots(TimeSlotMassAddRequest request)
        => await fieldSetupService.CreateTimeSlotVariants(new CreateTimeSlotVariantsRequest(
            request.FieldId,
            request.Prefix,
            request.Date,
            request.StartTime,
            request.EndTime,
            request.TimeSlotInMinutes,
            request.BreakInMinutes));

    public async Task SortTimeSlotsByStartTime(ProjectFieldIdentification fieldId)
        => await fieldSetupService.SortTimeSlotVariantsByStartTime(fieldId);

    public async Task SortVariantsByLabel(ProjectFieldIdentification fieldId)
        => await fieldSetupService.SortFieldVariants(fieldId.ProjectId.Value, fieldId.ProjectFieldId);

    public async Task CreateVariants(FieldValuesMassAddRequest request)
        => await fieldSetupService.CreateFieldValueVariants(request.FieldId, request.ValuesToAdd);

    public async Task<ProjectFieldSettingsViewModel> GetFieldSettings(ProjectIdentification projectId)
    {
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(projectId);
        return new ProjectFieldSettingsViewModel()
        {
            ProjectId = projectId,
            HasEditAccess = projectInfo.HasMasterAccess(currentUserAccessor, Permission.CanChangeFields),
            NameField = projectInfo.CharacterNameField?.Id,
            DescriptionField = projectInfo.CharacterDescriptionField?.Id,
            NameFieldCandidates = [.. projectInfo.GetUnboundCharacterNameFieldCandidates().Select(f => f.Name)],
        };
    }

    public async Task SaveFieldSettings(ProjectFieldSettingsViewModel model)
        => await fieldSetupService.SetFieldSettingsAsync(new FieldSettingsRequest()
        {
            ProjectId = model.ProjectId,
            NameField = model.NameField,
            DescriptionField = model.DescriptionField,
        });

    public async Task<ProjectFieldFormViewModel> GetFieldForEdit(ProjectFieldIdentification fieldId)
    {
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(fieldId.ProjectId);
        var field = projectInfo.UnsortedFields.SingleOrDefault(f => f.Id == fieldId)
            ?? throw new JoinRpgEntityNotFoundException(fieldId.ProjectFieldId, nameof(ProjectFieldInfo));
        return field.ToFormViewModel();
    }

    public async Task<ProjectFieldIdentification> CreateField(ProjectFieldFormViewModel model)
        => await fieldSetupService.AddField(ToCreateRequest(model));

    public async Task UpdateField(ProjectFieldFormViewModel model)
        => await fieldSetupService.UpdateFieldParams(ToUpdateRequest(model));

    /// <summary>
    /// Как прежняя MVC-форма: цены и программного ID при создании нет, а в распечатки
    /// попадает поле персонажа, которое видит игрок.
    /// </summary>
    internal static CreateFieldRequest ToCreateRequest(ProjectFieldFormViewModel model)
    {
        if (!model.IsCreating)
        {
            throw new ArgumentException("Форма правки поля передана на создание поля", nameof(model));
        }
        return new CreateFieldRequest(
            model.ProjectId,
            (ProjectFieldType)model.FieldViewType,
            model.Name,
            model.DescriptionEditable,
            model.CanPlayerEdit,
            GetVisibility(model),
            (FieldBoundTo)model.FieldBoundTo,
            (MandatoryStatus)model.MandatoryStatus,
            GetShowForGroups(model),
            model.ValidForNpc,
            includeInPrint: model.FieldBoundTo == FieldBoundToViewModel.Character && model.CanPlayerView,
            model.ShowForUnApprovedClaim,
            price: 0,
            model.MasterDescriptionEditable,
            programmaticValue: null);
    }

    /// <summary>
    /// Тип и привязку поля после создания не меняют — из формы они не берутся.
    /// </summary>
    internal static UpdateFieldRequest ToUpdateRequest(ProjectFieldFormViewModel model)
        => new(
            model.FieldId ?? throw new ArgumentException("Форма создания поля передана на правку поля", nameof(model)),
            model.Name,
            model.DescriptionEditable,
            model.CanPlayerEdit,
            GetVisibility(model),
            (MandatoryStatus)model.MandatoryStatus,
            GetShowForGroups(model),
            model.ValidForNpc,
            model.IncludeInPrint,
            model.ShowForUnApprovedClaim,
            model.Price,
            model.MasterDescriptionEditable,
            model.ProgrammaticValue);

    // Запрос в обход формы может прислать "showForGroups": null — это «без ограничений», а не 500.
    private static CharacterGroupIdentification[] GetShowForGroups(ProjectFieldFormViewModel model)
        => model.ShowForGroups ?? [];

    // «Публичное, но скрыто от игрока» сюда не доходит: его отсекает валидация формы (ModelState в webapi).
    private static ProjectFieldVisibility GetVisibility(ProjectFieldFormViewModel model)
        => ProjectFieldVisibilityExtensions.FromFlags(model.IsPublic, model.CanPlayerView);
}
