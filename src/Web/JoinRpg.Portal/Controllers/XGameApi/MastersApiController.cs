using JoinRpg.Portal.Infrastructure.Authorization;
using JoinRpg.WebPortal.Managers.Projects;
using JoinRpg.XGameApi.Contract;
using Microsoft.AspNetCore.Mvc;

namespace JoinRpg.Portal.Controllers.XGameApi;

[Route("x-game-api/{projectId}/masters"), XGameMasterAuthorize]
public class MastersApiController(IProjectApiViewService projectApiViewService) : XGameApiController
{
    /// <summary>
    /// Active masters of the project, including those hidden from players. Contacts are not returned.
    /// </summary>
    /// <param name="projectId">Project ID</param>
    [HttpGet]
    [Route("")]
    public async Task<IReadOnlyCollection<ProjectMaster>> GetMasters(int projectId)
    {
        return await projectApiViewService.GetMasters(new ProjectIdentification(projectId));
    }
}
