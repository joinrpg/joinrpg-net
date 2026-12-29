using JoinRpg.Common.WebInfrastructure;
using JoinRpg.Mcp;
using JoinRpg.Portal.Controllers.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace JoinRpg.Portal.Controllers;

/// <summary>
/// Страницы о MCP-сервере для людей: пояснение тому, кто открыл его адрес в браузере (#6887), и список инструментов.
/// </summary>
/// <remarks>
/// Сам MCP обслуживает только POST, и на GET /mcp MCP-клиент ждёт 405. Поэтому статус остаётся 405 для всех:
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

    /// <summary>Публичный список инструментов: до подключения <c>tools/list</c> никто не увидит, он требует входа.</summary>
    [HttpGet("/mcp/tools")]
    public ActionResult Tools()
        => HttpContext.RequestServices.IsJoinMcpEnabled()
            ? View(HttpContext.RequestServices.GetJoinMcpTools())
            : NotFound();
}
