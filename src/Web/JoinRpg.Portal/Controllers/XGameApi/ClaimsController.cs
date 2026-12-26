using JoinRpg.Portal.Infrastructure.Authorization;
using JoinRpg.WebPortal.Managers.Claims;
using JoinRpg.XGameApi.Contract;
using Microsoft.AspNetCore.Mvc;

namespace JoinRpg.Portal.Controllers.XGameApi;

[Route("x-game-api/{projectId}/claims"), XGameMasterAuthorize()]
public class ClaimsApiController(IClaimApiViewService claimApiViewService) : XGameApiController
{
    /// <summary>
    /// Search claims in any status, including declined ones (same search as MCP search_claims).
    /// Returns at most 50 claims, recently updated first; TotalCount tells how many claims match.
    /// </summary>
    /// <param name="projectId">Project ID</param>
    /// <param name="query">
    /// Claim id, or part of the character name, player display name or player nicknames.
    /// Search by full name or email is not supported.
    /// </param>
    /// <param name="status">
    /// Exactly one of: Any (default), Active, Discussion, Approved, OnHold, Declined
    /// </param>
    /// <param name="characterGroupId">
    /// Character group, including nested subgroups. Groups are those of the character: values chosen
    /// in a claim that is not approved do not put it into field-variant special groups.
    /// </param>
    /// <param name="responsibleMasterUserId">User id of the master responsible for the claim</param>
    [HttpGet]
    [Route("")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ClaimSearchResult> Search(
        int projectId,
        [FromQuery] string? query = null,
        [FromQuery] ClaimStatusFilterEnum status = ClaimStatusFilterEnum.Any,
        [FromQuery] int? characterGroupId = null,
        [FromQuery] int? responsibleMasterUserId = null)
    {
        var project = new ProjectIdentification(projectId);
        return await claimApiViewService.SearchClaims(
            project,
            new ClaimSearchFilter(
                query,
                status,
                CharacterGroupIdentification.FromOptional(project, characterGroupId),
                UserIdentification.FromOptional(responsibleMasterUserId)));
    }

    /// <summary>
    /// Claim details
    /// </summary>
    [HttpGet]
    [Route("{claimId}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesDefaultResponseType]
    public async Task<ActionResult<ClaimDetails>> GetOne(int projectId, int claimId)
    {
        return await claimApiViewService.GetClaimOrDefault(new ClaimIdentification(projectId, claimId)) is { } claim
            ? claim
            : NotFound();
    }
}
