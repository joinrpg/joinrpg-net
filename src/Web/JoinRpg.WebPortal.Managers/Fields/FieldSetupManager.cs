using JoinRpg.Data.Interfaces;
using JoinRpg.Interfaces;
using JoinRpg.Web.ProjectMasterTools.Fields;
using JoinRpg.WebPortal.Managers.Fields;
using JoinRpg.WebPortal.Managers.Interfaces;

namespace JoinRpg.WebPortal.Managers;

/// <summary>
/// Operations on fields
/// </summary>
public class FieldSetupManager
{
    private ICurrentUserAccessor CurrentUser { get; }
    private IProjectMetadataRepository ProjectMetadataRepository { get; }
    private ICurrentProjectAccessor CurrentProject { get; }

    /// <summary>
    /// ctor
    /// </summary>
    public FieldSetupManager(
        ICurrentUserAccessor currentUser,
        IProjectMetadataRepository projectMetadataRepository,
        ICurrentProjectAccessor currentProject
        )
    {
        CurrentUser = currentUser;
        ProjectMetadataRepository = projectMetadataRepository;
        CurrentProject = currentProject;
    }

    /// <summary>
    /// Get all active fields
    /// </summary>
    public async Task<GameFieldListViewModel?> GetActiveAsync() => await GetFieldsImpl(FieldNavigationPage.ActiveFieldsList, field => field.IsActive);

    /// <summary>
    /// Get all inactive fields
    /// </summary>
    public async Task<GameFieldListViewModel?> GetInActiveAsync() => await GetFieldsImpl(FieldNavigationPage.DeletedFieldsList, field => !field.IsActive);

    /// <summary>
    /// Навигация по разделу полей — для страниц создания и правки поля.
    /// </summary>
    public async Task<FieldNavigationModel> GetNavigationAsync(ProjectIdentification projectId, FieldNavigationPage page)
    {
        var projectInfo = await ProjectMetadataRepository.GetProjectMetadata(projectId);
        return GetNavigation(page, projectInfo);
    }

    /// <summary>
    /// Список значений поля для страницы его правки; <c>null</c>, если у поля такого типа значений нет.
    /// </summary>
    public async Task<FieldVariantsListModel?> GetValuesListAsync(ProjectFieldIdentification fieldId)
    {
        var projectInfo = await ProjectMetadataRepository.GetProjectMetadata(fieldId.ProjectId);
        return projectInfo.GetFieldById(fieldId).ToValuesListModel();
    }

    private async Task<GameFieldListViewModel?> GetFieldsImpl(
        FieldNavigationPage page,
        Func<ProjectFieldInfo, bool> predicate)
    {
        var projectInfo = await ProjectMetadataRepository.GetProjectMetadata(CurrentProject.ProjectId);
        var fields = projectInfo.SortedFields.Where(predicate).ToViewModels(projectInfo, CurrentUser.UserIdentification);
        FieldNavigationModel navigation = GetNavigation(page, projectInfo);
        return new GameFieldListViewModel(navigation, fields);
    }

    private static FieldNavigationModel GetNavigation(FieldNavigationPage page, ProjectInfo projectInfo)
    {
        return new FieldNavigationModel
        {
            Page = page,
            ProjectId = projectInfo.ProjectId,
            DefaultTemplateCharacterId = projectInfo.ClaimSettings.DefaultTemplate,
            UnboundNameFieldCandidates = [.. projectInfo.GetUnboundCharacterNameFieldCandidates().Select(f => f.Name)],
        };
    }
}
