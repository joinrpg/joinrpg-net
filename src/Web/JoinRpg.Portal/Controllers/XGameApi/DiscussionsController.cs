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
}
