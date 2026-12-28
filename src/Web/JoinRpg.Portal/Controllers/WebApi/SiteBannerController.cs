using JoinRpg.DomainTypes.SiteBanners;
using JoinRpg.Portal.Infrastructure.Authorization;
using JoinRpg.Web.AdminTools.SiteBanners;
using Microsoft.AspNetCore.Mvc;

namespace JoinRpg.Portal.Controllers.WebApi;

/// <summary>
/// Управление баннерами сайта (ADR034).
/// </summary>
/// <remarks><c>[IgnoreAntiforgeryToken]</c> нет сознательно: остров присылает токен заголовком.</remarks>
[Route("/webapi/SiteBanner/[action]")]
[AdminAuthorize]
public class SiteBannerController(ISiteBannerClient client) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SiteBannerViewModel>>> GetLatest() => Ok(await client.GetLatest());

    [HttpPost]
    public async Task<ActionResult> Publish([FromBody] SiteBannerPublishRequest request)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }
        await client.Publish(request);
        return Ok();
    }

    [HttpPost]
    public async Task<ActionResult> ChangeText([FromQuery] int bannerId, [FromBody] SiteBannerTextRequest request)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }
        await client.ChangeText(new SiteBannerIdentification(bannerId), request);
        return Ok();
    }

    [HttpPost]
    public async Task<ActionResult> Withdraw([FromQuery] int bannerId)
    {
        await client.Withdraw(new SiteBannerIdentification(bannerId));
        return Ok();
    }
}
