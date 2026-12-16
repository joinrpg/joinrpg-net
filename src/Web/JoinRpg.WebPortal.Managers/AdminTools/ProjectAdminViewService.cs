using JoinRpg.Services.Interfaces.Projects;
using JoinRpg.Web.AdminTools;

namespace JoinRpg.WebPortal.Managers.AdminTools;

internal class ProjectAdminViewService(IProjectService projectService) : IProjectAdminClient
{
    public Task CloseProject(ProjectIdentification projectId) => projectService.CloseProject(projectId, publishPlot: false);
}
