using System.ComponentModel.DataAnnotations;
using JoinRpg.Portal.Infrastructure.Authorization;
using JoinRpg.WebPortal.Managers.Comments;
using JoinRpg.XGameApi.Contract;
using Microsoft.AspNetCore.Mvc;

namespace JoinRpg.Portal.Controllers.XGameApi;

[Route("x-game-api/{projectId}/discussions"), XGameMasterAuthorize()]
public class DiscussionsApiController(ICommentApiViewService commentApiViewService) : XGameApiController
{
    /// <summary>
    /// Comments of a claim or forum thread discussion, including those hidden from the player.
    /// Returns the latest comments, oldest first. Does not mark the discussion as read.
    /// </summary>
    /// <param name="projectId">Project ID</param>
    /// <param name="discussionId">Discussion id, for example CommentDiscussionId of a claim</param>
    /// <param name="limit">How many comments to return, from 1 to 50</param>
    /// <param name="beforeCommentId">
    /// Return only comments older than this one. To read a long discussion, pass the id of the first
    /// comment from the previous response while HasOlderComments is true.
    /// </param>
    /// <response code="404">There is no such discussion in the project, or no such comment in the discussion</response>
    [HttpGet]
    [Route("{discussionId}/comments")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DiscussionComments>> GetComments(
        int projectId,
        int discussionId,
        [FromQuery, Range(1, ICommentApiViewService.MaxComments)] int limit = ICommentApiViewService.MaxComments,
        [FromQuery] int? beforeCommentId = null)
    {
        return await commentApiViewService.GetCommentsOrDefault(
            new ProjectIdentification(projectId),
            new CommentDiscussionId(discussionId),
            limit,
            CommentId.FromOptional(beforeCommentId)) is { } comments
            ? comments
            : NotFound();
    }

    /// <summary>
    /// Add a comment to a claim or forum thread discussion on behalf of the current user, who has to be a master
    /// of the project.
    /// Server appends the last paragraph "Отправлено через API" in italics to the text. There is no way to turn it
    /// off, do not add it yourself.
    /// Subscribed masters are notified about any comment. If the comment is visible to the player, the player
    /// is notified too, and a claim just submitted by the player (AddedByUser) becomes Discussed. In a forum thread
    /// visible to players, all players with approved claims in the thread's group are notified.
    /// In a claim where the current user is the player, a visible comment counts as the player's reply: it turns
    /// an invitation (AddedByMaster) into Discussed, but not a claim just submitted.
    /// A comment can not be edited or deleted with this API.
    /// If the response is 5xx, the comment could have been saved already: check it with GET comments before retrying.
    /// </summary>
    /// <param name="projectId">Project ID</param>
    /// <param name="discussionId">Discussion id, for example CommentDiscussionId of a claim</param>
    /// <param name="request">Comment</param>
    /// <response code="400">Text is empty, or a required property is missing</response>
    /// <response code="403">Current user is not a master of the project</response>
    /// <response code="404">There is no such discussion in the project, or no such parent comment in the discussion</response>
    /// <response code="409">
    /// Reply to a hidden comment would be visible to the player, or the project is blocked,
    /// or it is archived (forum threads only: claims of an archived project can be commented)
    /// </response>
    [HttpPost]
    [Route("{discussionId}/comments")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AddedComment>> AddComment(int projectId, int discussionId, [FromBody] AddCommentRequest request)
    {
        // Остальные отказы домена переводит в коды ответов WebApiExceptionHandler.
        try
        {
            return await commentApiViewService.AddCommentOrDefault(
                new ProjectIdentification(projectId),
                new CommentDiscussionId(discussionId),
                request.Text,
                request.IsVisibleToPlayer,
                CommentId.FromOptional(request.ParentCommentId),
                CommentApiSource.XGameApi) is { } comment
                ? comment
                : NotFound();
        }
        catch (FieldRequiredException)
        {
            return BadRequest("text is required");
        }
    }
}
