using JoinRpg.DomainTypes.Plots;
using JoinRpg.Portal.Infrastructure.Authorization;
using JoinRpg.Web.Plots;
using JoinRpg.Web.Plots.Elements;
using JoinRpg.Web.Plots.Folders;
using Microsoft.AspNetCore.Mvc;

namespace JoinRpg.Portal.Controllers.WebApi;

[Route("/webapi/plots/[action]")]
[IgnoreAntiforgeryToken]
[RequireMaster]
public class PlotController(IPlotClient client) : ControllerBase
{
    [HttpGet]
    public async Task<PlotFolderDto[]> GetPlotFoldersList(int projectId)
     => await client.GetPlotFoldersList(new ProjectIdentification(projectId));

    [HttpPost]
    [RequireMaster(Permission.CanManagePlots)]
    public async Task<ActionResult> UnPublishVersion([FromQuery] ProjectIdentification projectId, [FromQuery] PlotVersionIdentification plotVersion)
    {
        if (projectId != plotVersion.ProjectId)
        {
            return Unauthorized();
        }
        await client.UnPublishVersion(plotVersion);
        return Ok();
    }

    [HttpPost]
    [RequireMaster(Permission.CanManagePlots)]
    public async Task<ActionResult> DeleteElement([FromQuery] ProjectIdentification projectId, [FromQuery] PlotElementIdentification elementId)
    {
        if (projectId != elementId.ProjectId)
        {
            return Unauthorized();
        }
        await client.DeleteElement(elementId);
        return Ok();
    }

    [HttpPost]
    [RequireMaster(Permission.CanManagePlots)]
    public async Task<ActionResult> UnDeleteElement([FromQuery] ProjectIdentification projectId, [FromQuery] PlotElementIdentification elementId)
    {
        if (projectId != elementId.ProjectId)
        {
            return Unauthorized();
        }
        await client.UnDeleteElement(elementId);
        return Ok();
    }

    [HttpPost]
    [RequireMaster(Permission.CanManagePlots)]
    public async Task<ActionResult> PublishVersion([FromQuery] ProjectIdentification projectId, [FromBody] PublishPlotElementViewModel viewModel)
    {
        if (projectId != viewModel.ProjectId)
        {
            return Unauthorized();
        }
        await client.PublishVersion(viewModel);
        return Ok();
    }

    [HttpPost]
    [RequireMaster(Permission.CanManagePlots)]
    public async Task<ActionResult<PlotFolderIdentification>> CreatePlotFolder([FromQuery] ProjectIdentification projectId, [FromBody] PlotFolderFormViewModel? model)
    {
        if (model is null || !model.IsCreating)
        {
            return BadRequest();
        }
        if (projectId != model.ProjectId)
        {
            return Unauthorized();
        }
        if (!ModelState.IsValid)
        {
            return ValidationErrors();
        }

        try
        {
            return Ok(await client.CreatePlotFolder(model));
        }
        catch (FieldRequiredException)
        {
            return TitleRequired();
        }
    }

    [HttpPost]
    [RequireMaster(Permission.CanManagePlots)]
    public async Task<ActionResult> UpdatePlotFolder([FromQuery] ProjectIdentification projectId, [FromBody] PlotFolderFormViewModel? model)
    {
        if (model is null || model.PlotFolderId is null)
        {
            return BadRequest();
        }
        if (projectId != model.ProjectId || projectId != model.PlotFolderId.ProjectId)
        {
            return Unauthorized();
        }
        if (!ModelState.IsValid)
        {
            return ValidationErrors();
        }

        try
        {
            await client.UpdatePlotFolder(model);
            return Ok();
        }
        catch (FieldRequiredException)
        {
            return TitleRequired();
        }
    }

    // Единственное обязательное поле сюжета — название: сервис отказывает, если в нём одни теги.
    private BadRequestObjectResult TitleRequired() => BadRequest("Необходимо указать название сюжета, а не только теги");

    // Без [ApiController] невалидная форма доходит до сервиса — отказываем текстом, который форма покажет мастеру.
    private BadRequestObjectResult ValidationErrors()
        => BadRequest(string.Join(" ", ModelState.Values
            .SelectMany(entry => entry.Errors)
            .Select(error => error.ErrorMessage)));
}
