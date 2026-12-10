using JoinRpg.Common.KogdaIgraClient;
using JoinRpg.Data.Interfaces;
using JoinRpg.Interfaces;
using JoinRpg.Web.AdminTools;
using JoinRpg.Web.ProjectCommon.Projects;
using JoinRpg.WebPortal.Managers.AdminTools;

namespace JoinRpg.WebPortal.Managers.Projects;

internal class ProjectListViewService(
    IProjectRepository projectRepository,
    IOptions<KogdaIgraOptions> kograIgraOptions,
    ICurrentUserAccessor currentUserAccessor
    ) : IProjectListClient, IProjectListForAdminClient
{
    public async Task<List<ProjectLinkViewModel>> GetProjects(ProjectSelectionCriteria projectSelectionCriteria)
    {
        ProjectListSpecification spec = GetSpecification(currentUserAccessor.UserIdentificationOrDefault, projectSelectionCriteria);

        var projects = await projectRepository.GetProjectsBySpecification(spec);
        return [.. projects
            .Select(p => new ProjectLinkViewModel(p.ProjectId, p.ProjectName))
            .OrderBy(p => p.ProjectName)];
    }

    async Task<List<ProjectAdminListItemViewModel>> IProjectListForAdminClient.GetProjectsForAdmin(ProjectSelectionCriteria projectSelectionCriteria)
    {
        ProjectListSpecification spec = GetSpecification(currentUserAccessor.UserIdentificationOrDefault, projectSelectionCriteria);

        var projects = await projectRepository.GetProjectsBySpecification(spec);
        var lastUpdateDates = await projectRepository.GetLastUpdateDates([.. projects.Select(p => p.ProjectId)]);
        // Проекты без строк активности не показываем — как при inner join с агрегацией дат до #6352.
        return [.. projects
            .Where(p => lastUpdateDates.ContainsKey(p.ProjectId))
            .Select(p => new ProjectAdminListItemViewModel(
                p.ProjectId,
                p.ProjectName,
                lastUpdateDates[p.ProjectId],
                KiLinks: p.KiLinks?.Select(x => x.ToViewModel(kograIgraOptions.Value)).ToList(),
                DeletedKiLinks: [.. p.InactiveKiLinks.Select(x => x.ToViewModel(kograIgraOptions.Value))]
                ))];
    }

    internal static ProjectListSpecification GetSpecification(UserIdentification? userId, ProjectSelectionCriteria projectSelectionCriteria)
    {
        return projectSelectionCriteria switch
        {
            ProjectSelectionCriteria.ForCloning when userId is not null => ProjectListSpecification.ForCloning(userId),
            ProjectSelectionCriteria.ActiveWithMyMasterAccess when userId is not null => ProjectListSpecification.ActiveWithMyMasterAccess(userId),
            ProjectSelectionCriteria.ActiveWithoutKogdaIgra => ProjectListSpecification.ActiveProjectsWithoutKogdaIgra,
            ProjectSelectionCriteria.All => ProjectListSpecification.All,
            ProjectSelectionCriteria.Active => ProjectListSpecification.Active,
            _ => throw new NotImplementedException()
        };
    }
}
