using JoinRpg.DomainTypes.Plots;
using JoinRpg.Portal.Infrastructure.Authorization;
using JoinRpg.Services.Interfaces;
using JoinRpg.WebPortal.Managers.Plots;
using JoinRpg.XGameApi.Contract;
using Microsoft.AspNetCore.Mvc;

namespace JoinRpg.Portal.Controllers.XGameApi;

[Route("x-game-api/{projectId}/plots"), XGameMasterAuthorize()]
public class PlotsApiController(IPlotApiViewService plotApiViewService) : XGameApiController
{
    private const int MaxPlotsPerRequest = 20;

    /// <summary>
    /// Search plots by title, tags and summary; without parameters returns all plots of the project.
    /// Texts of plot elements are not searched here, use plots/elements for that.
    /// Returns 20 plots at a time in the order set by masters. Deleted plots are never returned.
    /// </summary>
    /// <param name="projectId">Project ID</param>
    /// <param name="query">
    /// Words separated by spaces. Each of them has to be found in the title, tags or summary. Part of a word is enough.
    /// </param>
    /// <param name="status">
    /// Exactly one of: Any (default), InWork, Completed
    /// </param>
    /// <param name="afterPlotFolderId">Id of the last plot of the previous page. Omit it to get the first page.</param>
    /// <response code="404">There is no plot afterPlotFolderId in the project: start from the first page</response>
    [HttpGet]
    [Route("")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<PlotSearchResult> Search(
        int projectId,
        [FromQuery] string? query = null,
        [FromQuery] PlotStatusFilterEnum status = PlotStatusFilterEnum.Any,
        [FromQuery] int? afterPlotFolderId = null)
    {
        var project = new ProjectIdentification(projectId);
        return await plotApiViewService.SearchPlots(project, query, status, ToAfter(project, afterPlotFolderId));
    }

    /// <summary>
    /// Plot with last versions of all its elements, including texts for masters only
    /// </summary>
    /// <response code="404">There is no such plot in the project, or it is deleted</response>
    [HttpGet]
    [Route("{plotFolderId}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlotInfo>> GetOne(int projectId, int plotFolderId)
    {
        return (await plotApiViewService.GetPlots(new ProjectIdentification(projectId), [plotFolderId])).SingleOrDefault() is { } plot
            ? plot
            : NotFound();
    }

    /// <summary>
    /// Change title, tags, summary or TODO of a plot. Omitted or null properties are left as they are.
    /// Returns the saved plot. Plot elements can not be changed with this method.
    /// </summary>
    /// <param name="projectId">Project ID</param>
    /// <param name="plotFolderId">Plot folder id</param>
    /// <param name="request">What to change, at least one property is required</param>
    /// <response code="400">Nothing to change is passed, title is empty or contains a #tag, or one of tags is invalid</response>
    /// <response code="403">Current user is not a master of the project or is not allowed to manage plots</response>
    /// <response code="404">There is no such plot in the project, or it is deleted</response>
    /// <response code="409">The project is archived or blocked</response>
    [HttpPost]
    [Route("{plotFolderId}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PlotInfo>> Update(int projectId, int plotFolderId, [FromBody] UpdatePlotRequest request)
    {
        var changes = new PlotFolderChanges
        {
            Title = request.Title,
            Tags = request.Tags,
            Summary = request.Summary,
            Todo = request.Todo,
        };

        // Остальные отказы домена переводит в коды ответов WebApiExceptionHandler.
        try
        {
            return await plotApiViewService.UpdatePlot(
                new PlotFolderIdentification(projectId, plotFolderId), changes, PlotEditSource.XGameApi) is { } plot
                ? plot
                : NotFound();
        }
        catch (Exception refusal) when (refusal is FieldRequiredException or JoinValidationException)
        {
            return BadRequest(refusal.Message);
        }
    }

    /// <summary>
    /// Several plots at once, with last versions of all their elements, including texts for masters only.
    /// Returned in the order of ids. Plots that do not exist in the project or are deleted are skipped.
    /// </summary>
    /// <param name="projectId">Project ID</param>
    /// <param name="ids">Plot folder ids, from 1 to 20</param>
    [HttpGet]
    [Route("by-ids")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IEnumerable<PlotInfo>>> GetByIds(int projectId, [FromQuery] int[] ids)
    {
        if (ids is not { Length: > 0 and <= MaxPlotsPerRequest })
        {
            return BadRequest($"ids is required, no more than {MaxPlotsPerRequest} at once");
        }

        return Ok(await plotApiViewService.GetPlots(new ProjectIdentification(projectId), ids));
    }

    /// <summary>
    /// Search in texts and TODO of plot elements, including those for masters only. Only last versions are searched.
    /// Pass query, mentionedCharacterId or both: then an element has to match both.
    /// Returns 20 elements at a time in the order set by masters, with a fragment instead of the full text.
    /// </summary>
    /// <param name="projectId">Project ID</param>
    /// <param name="query">
    /// Words separated by spaces, no more than 10 different words and 200 characters.
    /// All of them have to be found in the same element. Part of a word is enough.
    /// </param>
    /// <param name="mentionedCharacterId">
    /// Character mentioned in the text by a directive like %персонаж12 or %контакты12.
    /// A name written in plain words is found only by query.
    /// </param>
    /// <param name="afterPlotFolderId">PlotFolderId of the last element of the previous page, only together with afterPlotElementId</param>
    /// <param name="afterPlotElementId">PlotElementId of the last element of the previous page. Omit it to get the first page.</param>
    /// <response code="400">There is nothing to search for, query is too long, or only one of the two "after" ids is passed</response>
    /// <response code="404">
    /// There is no such character in the project, or the "after" element is not among the found ones: start from the first page
    /// </response>
    [HttpGet]
    [Route("elements")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlotElementSearchResult>> SearchElements(
        int projectId,
        [FromQuery] string? query = null,
        [FromQuery] int? mentionedCharacterId = null,
        [FromQuery] int? afterPlotFolderId = null,
        [FromQuery] int? afterPlotElementId = null)
    {
        if (afterPlotFolderId is null != afterPlotElementId is null)
        {
            return BadRequest("afterPlotFolderId and afterPlotElementId have to be passed together");
        }

        var project = new ProjectIdentification(projectId);
        try
        {
            return await plotApiViewService.SearchPlotElements(
                project,
                query,
                mentionedCharacterId is { } character ? new CharacterIdentification(project, character) : null,
                afterPlotFolderId is { } folder && afterPlotElementId is { } element
                    ? new PlotElementIdentification(project, folder, element)
                    : null);
        }
        catch (ArgumentException exception) when (exception.ParamName == nameof(query))
        {
            return BadRequest(
                $"query (no more than {IPlotApiViewService.MaxQueryWords} different words and {IPlotApiViewService.MaxQueryLength} characters) "
                + "or mentionedCharacterId is required");
        }
    }

    /// <summary>
    /// Plot element, any version of it
    /// </summary>
    /// <param name="projectId">Project ID</param>
    /// <param name="plotFolderId">Id of the plot this element belongs to</param>
    /// <param name="plotElementId">Plot element id</param>
    /// <param name="version">
    /// Version number, from 0 to LastVersion. Omit it to get the last version.
    /// To get what players see, pass PublishedVersion. If it is null, players do not see this element at all:
    /// do not request it for them, because without this parameter you get the last version, which is not published.
    /// </param>
    /// <response code="404">There is no such element in the plot, no such version, or the element or its plot is deleted</response>
    [HttpGet]
    [Route("{plotFolderId}/elements/{plotElementId}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlotElementInfo>> GetElement(
        int projectId, int plotFolderId, int plotElementId, [FromQuery] int? version = null)
    {
        var request = new PlotElementRequest { PlotFolderId = plotFolderId, PlotElementId = plotElementId, Version = version };
        return (await plotApiViewService.GetPlotElements(new ProjectIdentification(projectId), [request])).SingleOrDefault() is { } element
            ? element
            : NotFound();
    }

    /// <summary>
    /// Plots with elements addressed to the character or to the groups it belongs to.
    /// Mentions in texts do not count, and elements for masters only have no addressees: search for them with plots/elements.
    /// Returns 20 plots at a time in the order set by masters.
    /// </summary>
    /// <param name="projectId">Project ID</param>
    /// <param name="characterId">Character ID</param>
    /// <param name="afterPlotFolderId">Id of the last plot of the previous page. Omit it to get the first page.</param>
    /// <response code="404">
    /// There is no such character in the project, or plot afterPlotFolderId is not addressed to it: start from the first page
    /// </response>
    [HttpGet]
    [Route("~/x-game-api/{projectId}/characters/{characterId}/plots")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<PlotsForTarget> GetByCharacter(int projectId, int characterId, [FromQuery] int? afterPlotFolderId = null)
    {
        var project = new ProjectIdentification(projectId);
        return await plotApiViewService.GetPlotsForTarget(
            new CharacterIdentification(project, characterId), ToAfter(project, afterPlotFolderId));
    }

    /// <summary>
    /// Plots with elements addressed to the group or to the groups that contain it, i.e. common to all characters
    /// of the group. Elements addressed to subgroups or to single characters are not included.
    /// Returns 20 plots at a time in the order set by masters.
    /// </summary>
    /// <param name="projectId">Project ID</param>
    /// <param name="groupId">Character group ID</param>
    /// <param name="afterPlotFolderId">Id of the last plot of the previous page. Omit it to get the first page.</param>
    /// <response code="404">
    /// There is no such group in the project, or plot afterPlotFolderId is not addressed to it: start from the first page
    /// </response>
    [HttpGet]
    [Route("~/x-game-api/{projectId}/groups/{groupId}/plots")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<PlotsForTarget> GetByGroup(int projectId, int groupId, [FromQuery] int? afterPlotFolderId = null)
    {
        var project = new ProjectIdentification(projectId);
        return await plotApiViewService.GetPlotsForTarget(
            new CharacterGroupIdentification(project, groupId), ToAfter(project, afterPlotFolderId));
    }

    private static PlotFolderIdentification? ToAfter(ProjectIdentification projectId, int? afterPlotFolderId)
        => afterPlotFolderId is { } id ? new PlotFolderIdentification(projectId, id) : null;
}
