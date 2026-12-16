using JoinRpg.Portal.Infrastructure.Authorization;
using JoinRpg.Web.AdminTools;
using Microsoft.AspNetCore.Mvc;

namespace JoinRpg.Portal.Controllers.WebApi;

[Route("/webapi/ProjectAdmin/[action]")]
[AdminAuthorize]
public class ProjectAdminController(IProjectAdminClient projectAdminClient) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult> CloseProject([FromQuery] ProjectIdentification projectId)
    {
        await projectAdminClient.CloseProject(projectId);
        return Ok();
    }
}
