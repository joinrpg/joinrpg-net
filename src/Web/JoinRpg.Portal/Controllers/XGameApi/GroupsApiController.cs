using JoinRpg.Portal.Infrastructure.Authorization;
using JoinRpg.WebPortal.Managers.Projects;
using JoinRpg.XGameApi.Contract;
using Microsoft.AspNetCore.Mvc;

namespace JoinRpg.Portal.Controllers.XGameApi;

[Route("x-game-api/{projectId}/groups"), XGameMasterAuthorize]
public class GroupsApiController(IProjectApiViewService projectApiViewService) : XGameApiController
{
    /// <summary>
    /// Active character groups of the project as a flat list, including the root group and special groups
    /// of fields and field variants. Build the hierarchy by directParentGroupIds.
    /// </summary>
    /// <param name="projectId">Project ID</param>
    [HttpGet]
    [Route("")]
    public async Task<IEnumerable<ProjectOverviewGroup>> GetGroups(int projectId)
    {
        return (await projectApiViewService.GetOverview(new ProjectIdentification(projectId))).Groups;
    }
}
