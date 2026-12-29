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

    [HttpGet]
    [RequireMaster(Permission.CanManagePlots)]
    public async Task<ActionResult<PlotFolderFormViewModel>> GetPlotFolderForEdit([FromQuery] ProjectIdentification projectId, [FromQuery] PlotFolderIdentification plotFolderId)
    {
        if (projectId != plotFolderId.ProjectId)
        {
            return Unauthorized();
        }
        return Ok(await client.GetPlotFolderForEdit(plotFolderId));
    }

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
        catch (JoinValidationException refusal)
        {
            // Например, слишком длинный тег: текст отказа написан для мастера.
            return BadRequest(refusal.Message);
        }
    }

    // Вводные создаёт и правит любой мастер; что именно ему можно менять, решает сервис.
    [HttpPost]
    public async Task<ActionResult> CreatePlotElement([FromQuery] ProjectIdentification projectId, [FromBody] PlotElementCreateViewModel? model)
    {
        if (model is null)
        {
            return BadRequest();
        }
        if (projectId != model.ProjectId || (model.PlotFolderId is not null && projectId != model.PlotFolderId.ProjectId))
        {
            return Unauthorized();
        }
        return await SaveElement(() => client.CreatePlotElement(model));
    }

    [HttpPost]
    public async Task<ActionResult> UpdatePlotElement([FromQuery] ProjectIdentification projectId, [FromBody] PlotElementEditViewModel? model)
    {
        if (model is null || model.ElementId is null)
        {
            return BadRequest();
        }
        if (projectId != model.ProjectId || projectId != model.ElementId.ProjectId)
        {
            return Unauthorized();
        }
        return await SaveElement(() => client.UpdatePlotElement(model));
    }

    private async Task<ActionResult> SaveElement(Func<Task> save)
    {
        if (!ModelState.IsValid)
        {
            return ValidationErrors();
        }

        try
        {
            await save();
            return Ok();
        }
        catch (FieldRequiredException required)
        {
            return BadRequest($"{required.FieldName} — обязательное поле");
        }
        catch (JoinValidationException refusal)
        {
            // Тексты отказов вводной пишутся для мастера: сетка не выбрана или удалена.
            return BadRequest(refusal.Message);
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
