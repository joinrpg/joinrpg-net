namespace JoinRpg.Web.ProjectMasterTools.Fields;

public interface IProjectFieldOperationsClient
{
    Task Delete(ProjectFieldIdentification fieldId);
    Task DeleteVariant(ProjectFieldVariantIdentification variantId);
    Task DeleteUnusedVariants(ProjectFieldIdentification fieldId);
    Task CreateTimeSlots(TimeSlotMassAddRequest request);
    Task SortTimeSlotsByStartTime(ProjectFieldIdentification fieldId);
    Task SortVariantsByLabel(ProjectFieldIdentification fieldId);
    Task CreateVariants(FieldValuesMassAddRequest request);
    Task<ProjectFieldSettingsViewModel> GetFieldSettings(ProjectIdentification projectId);
    Task SaveFieldSettings(ProjectFieldSettingsViewModel model);

    /// <summary>Форма правки существующего поля.</summary>
    Task<ProjectFieldFormViewModel> GetFieldForEdit(ProjectFieldIdentification fieldId);

    /// <summary>Создать поле по форме в режиме создания (<see cref="ProjectFieldFormViewModel.FieldId"/> == null).</summary>
    Task<ProjectFieldIdentification> CreateField(ProjectFieldFormViewModel model);

    /// <summary>Сохранить форму правки поля (<see cref="ProjectFieldFormViewModel.FieldId"/> задан).</summary>
    Task UpdateField(ProjectFieldFormViewModel model);
}
