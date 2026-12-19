using JoinRpg.DomainTypes.Posting;
using JoinRpg.Portal.Infrastructure.Authorization;
using JoinRpg.Web.AdminTools.Advertisement;
using Microsoft.AspNetCore.Mvc;

namespace JoinRpg.Portal.Controllers.WebApi;

[Route("/webapi/PostingChannel/[action]")]
[AdminAuthorize]
public class PostingChannelController(IPostingChannelClient client) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ResolvedTelegramTargetDto>> ResolveLink([FromQuery] string link)
        => Ok(await client.ResolveLink(link));

    [HttpGet]
    public async Task<ActionResult<ChannelAccessDto>> CheckAccess([FromQuery] int channelId)
        => Ok(await client.CheckAccess(new PostingChannelIdentification(channelId)));

    [HttpPost]
    public async Task<ActionResult> CreateChannel([FromQuery] TelegramChatId chatId, [FromQuery] string? name, [FromQuery] int? messageThreadId)
    {
        // name необязателен для привязки: пустое название отклонит сервис с понятным сообщением.
        // Без [ApiController] нечисловой messageThreadId молча стал бы null — канал без темы вместо отказа
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }
        await client.CreateChannel(new CreateChannelRequest(
            new TelegramSendTarget(chatId, TelegramMessageThreadId.FromOptional(messageThreadId)), name ?? ""));
        return Ok();
    }
}
