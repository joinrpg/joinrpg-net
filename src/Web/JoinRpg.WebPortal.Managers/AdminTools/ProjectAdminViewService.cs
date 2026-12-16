using JoinRpg.Data.Interfaces;
using JoinRpg.Services.Interfaces.Projects;
using JoinRpg.Web.AdminTools;

namespace JoinRpg.WebPortal.Managers.AdminTools;

internal class ProjectAdminViewService(IProjectService projectService, IProjectRepository projectRepository) : IProjectAdminClient
{
    public async Task<ProblemProjectsViewModel> GetProblemProjects()
    {
        var blocked = await projectRepository.GetBlockedProjects();
        var stale = await projectRepository.GetStaleProjects(DateTime.Now.AddMonths(-4));
        return new ProblemProjectsViewModel([.. blocked.Select(ToViewModel)], [.. stale.Select(ToViewModel)]);
    }

    private static ProblemProjectViewModel ToViewModel(ProjectWithUpdateDateDto project)
        => new(
            new ProjectIdentification(project.ProjectId),
            project.ProjectName,
            project.LastUpdated,
            project.KogdaIgraGameDate is { } gameDate ? DateOnly.FromDateTime(gameDate) : null);

    public Task CloseProject(ProjectIdentification projectId) => projectService.CloseProject(projectId, publishPlot: false);
}
