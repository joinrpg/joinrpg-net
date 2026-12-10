using JoinRpg.Portal.Infrastructure.Authorization;
using JoinRpg.Web.ProjectCommon;
using JoinRpg.Web.ProjectMasterTools.ProjectRolesLists;
using Microsoft.AspNetCore.Mvc;

namespace JoinRpg.Portal.Controllers.WebApi;

[Route("/webapi/project-roles-list/[action]")]
[RequireMaster]
[IgnoreAntiforgeryToken]
public class ProjectRolesListController(IProjectRolesListClient client, IRolesListSelectorClient selectorClient) : ControllerBase
{
    [HttpGet]
    public async Task<ProjectRolesListViewModel> GetList(ProjectIdentification projectId)
        => await client.GetList(projectId);

    [HttpGet]
    public async Task<ProjectRolesListDto[]> GetRolesListsList(ProjectIdentification projectId)
        => await selectorClient.GetRolesListsList(projectId);

    [HttpGet]
    public async Task<ProjectRolesList> GetById(ProjectRolesListIdentification targetId) => await client.GetById(targetId);

    [HttpPost]
    [RequireMaster(Permission.CanEditRoles)]
    public async Task<ActionResult> Remove([FromQuery] ProjectIdentification projectId, [FromBody] ProjectRolesListIdentification id)
    {
        if (id.ProjectId != projectId)
        {
            return BadRequest();
        }
        await client.Remove(id);
        return Ok();
    }

    [HttpPost]
    [RequireMaster(Permission.CanEditRoles)]
    public async Task<ActionResult<ProjectRolesListViewModel>> SetDefault([FromQuery] ProjectIdentification projectId, [FromBody] ProjectRolesListIdentification id)
    {
        if (id.ProjectId != projectId)
        {
            return BadRequest();
        }
        return Ok(await client.SetDefault(id));
    }

    [HttpPost]
    [RequireMaster(Permission.CanEditRoles)]
    public async Task<ActionResult<ProjectRolesListViewModel>> Create([FromQuery] ProjectIdentification projectId, [FromBody] AddProjectRolesListViewModel? model)
    {
        // Без [ApiController] невалидная модель (пустое имя, все контакты в публичной сетке) доходит до сервиса.
        if (model is null || !ModelState.IsValid)
        {
            return ValidationErrors();
        }
        return Ok(await client.Create(projectId, model));
    }

    [HttpPost]
    [RequireMaster(Permission.CanEditRoles)]
    public async Task<ActionResult<ProjectRolesListViewModel>> Update([FromQuery] ProjectIdentification projectId, [FromBody] ProjectRolesList? model)
    {
        if (model is null || model.ProjectRolesListId?.ProjectId != projectId)
        {
            return BadRequest();
        }
        if (string.IsNullOrWhiteSpace(model.Name))
        {
            return BadRequest("Укажите название сетки ролей");
        }
        return Ok(await client.Update(model));
    }

    // Текст ошибок форма покажет мастеру как причину отказа.
    private BadRequestObjectResult ValidationErrors()
        => BadRequest(string.Join(" ", ModelState.Values
            .SelectMany(entry => entry.Errors)
            .Select(error => error.ErrorMessage)));
}
