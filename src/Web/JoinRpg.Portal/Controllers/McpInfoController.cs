using JoinRpg.Common.WebInfrastructure;
using JoinRpg.Mcp;
using JoinRpg.Portal.Controllers.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace JoinRpg.Portal.Controllers;

/// <summary>
/// Пояснение для человека, открывшего адрес MCP-сервера в браузере (#6887).
/// </summary>
/// <remarks>
/// Сам MCP обслуживает только POST, и на GET MCP-клиент ждёт 405. Поэтому статус остаётся 405 для всех:
/// клиент смотрит на него, а браузер показывает человеку тело ответа.
/// </remarks>
[AllowAnonymous]
public class McpInfoController(IOptions<JoinRpgHostNamesOptions> hostNames) : JoinMvcControllerBase
{
    [HttpGet("/mcp")]
    public ActionResult Index()
    {
        if (!HttpContext.RequestServices.IsJoinMcpEnabled())
        {
            return NotFound();
        }

        Response.StatusCode = StatusCodes.Status405MethodNotAllowed;
        Response.Headers.Allow = HttpMethods.Post;
        return View(model: $"https://{hostNames.Value.MainHost}/mcp");
    }
}
