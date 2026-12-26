using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Server;
using OpenIddict.Abstractions;

namespace JoinRpg.Mcp;

/// <summary>
/// Отказ в вызове инструмента, на который у токена нет scope (ADR012 §4): HTTP 403 с <c>insufficient_scope</c>,
/// по которому клиент запрашивает недостающее право (step-up authorization).
/// </summary>
/// <remarks>
/// Из самого инструмента так ответить нельзя: к его вызову SDK уже начал ответ 200, и любое исключение
/// становится ошибкой внутри него. Поэтому имя инструмента читается из тела запроса до передачи в SDK.
/// Чего здесь разобрать не удалось, уходит дальше как есть: у инструмента есть своя проверка.
/// </remarks>
internal static class McpScopeChallenge
{
    /// <summary>Свободный код из серверного диапазона JSON-RPC; им же SDK отвечает на свои 403.</summary>
    private const int JsonRpcErrorCode = -32000;

    public static IEndpointConventionBuilder ChallengeInsufficientScope(this IEndpointConventionBuilder endpoints)
    {
        endpoints.Add(endpoint =>
        {
            var next = endpoint.RequestDelegate
                ?? throw new InvalidOperationException($"У эндпоинта {endpoint.DisplayName} нет обработчика");

            endpoint.RequestDelegate = async context =>
            {
                if (await FindMissingScope(context) is { } missing)
                {
                    await WriteChallenge(context, missing.Scope, missing.RequestId);
                    return;
                }
                await next(context);
            };
        });
        return endpoints;
    }

    private static async Task<(string Scope, JsonElement? RequestId)?> FindMissingScope(HttpContext context)
    {
        if (await ReadMessage(context) is not { ValueKind: JsonValueKind.Object } message
            || GetString(message, "method") != "tools/call"
            || !message.TryGetProperty("params", out var parameters)
            || GetString(parameters, "name") is not { } toolName)
        {
            return null;
        }

        var tools = context.RequestServices.GetRequiredService<IOptions<McpServerOptions>>().Value.ToolCollection;
        if (tools is null
            || !tools.TryGetPrimitive(toolName, out var tool)
            || tool.Metadata.OfType<McpRequiredScopeAttribute>().SingleOrDefault() is not { Scope: var scope }
            || context.User.HasScope(scope))
        {
            return null;
        }

        return (scope, message.TryGetProperty("id", out var id) ? id : null);
    }

    private static async Task<JsonElement?> ReadMessage(HttpContext context)
    {
        if (!HttpMethods.IsPost(context.Request.Method) || !context.Request.HasJsonContentType())
        {
            return null;
        }

        context.Request.EnableBuffering();
        try
        {
            return await context.Request.ReadFromJsonAsync<JsonElement>(context.RequestAborted);
        }
        catch (JsonException)
        {
            // На негодный JSON ответит SDK.
            return null;
        }
        finally
        {
            context.Request.Body.Position = 0;
        }
    }

    private static string? GetString(JsonElement element, string propertyName)
    {
        if (element.ValueKind != JsonValueKind.Object
            || !element.TryGetProperty(propertyName, out var property)
            || property.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        try
        {
            return property.GetString();
        }
        catch (InvalidOperationException)
        {
            // Одиночный суррогат ("\ud800"): JSON верный, а строки из него не получается. Ответит SDK.
            return null;
        }
    }

    private static async Task WriteChallenge(HttpContext context, string scope, JsonElement? requestId)
    {
        var request = context.Request;
        // Тот же адрес, что SDK отдаёт в 401: наружу метод, который его строит, не выставлен.
        var resourceMetadata =
            $"{request.Scheme}://{request.Host.ToUriComponent()}{request.PathBase}/.well-known/oauth-protected-resource{request.Path}";

        context.Response.Headers.WWWAuthenticate =
            $"Bearer error=\"insufficient_scope\", scope=\"{McpScopes.ForStepUp(scope)}\", resource_metadata=\"{resourceMetadata}\"";

        // Тело обязательно: пустой 403 UseStatusCodePagesWithReExecute заменит HTML-страницей ошибки.
        await Results.Json(
                new
                {
                    jsonrpc = "2.0",
                    id = requestId,
                    error = new { code = JsonRpcErrorCode, message = McpScopes.GetMissingScopeMessage(scope) },
                },
                statusCode: StatusCodes.Status403Forbidden)
            .ExecuteAsync(context);
    }
}
