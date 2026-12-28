using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace JoinRpg.Mcp;

/// <summary>
/// Отказы инструментов (<see cref="McpException"/>) — в лог уровнем Information. SDK пишет любое исключение
/// инструмента как ERROR «unhandled exception», и настоящие сбои среди них теряются (#6896).
/// </summary>
internal static class McpRefusalLogging
{
    public static IMcpServerBuilder WithRefusalLogging(this IMcpServerBuilder builder)
    {
        _ = builder.Services.AddOptions<McpServerOptions>().Configure<ILoggerFactory>((options, loggerFactory) =>
        {
            var logger = loggerFactory.CreateLogger(typeof(McpRefusalLogging));
            options.Filters.Request.CallToolFilters.Add(next => (request, cancellationToken) =>
                InvokeAsync(next, request, logger, cancellationToken));
        });
        return builder;
    }

    private static async ValueTask<CallToolResult> InvokeAsync(
        McpRequestHandler<CallToolRequestParams, CallToolResult> next,
        RequestContext<CallToolRequestParams> request,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        try
        {
            return await next(request, cancellationToken);
        }
        // McpProtocolException SDK отдаёт клиенту ошибкой JSON-RPC, а не ответом инструмента, — это его дело.
        catch (McpException exception) when (exception is not McpProtocolException)
        {
            var toolName = request.Params?.Name;
            // Причина внутри значит, что инструмент не уверен, чья это ошибка: оставляем её заметной и со стектрейсом.
            logger.Log(
                exception.InnerException is null ? LogLevel.Information : LogLevel.Warning,
                exception.InnerException,
                "Инструмент MCP {ToolName} отказал: {Refusal}", toolName, exception.Message);

            // Тот же ответ, что дал бы SDK, если бы исключение дошло до него.
            return new CallToolResult
            {
                IsError = true,
                Content = [new TextContentBlock { Text = $"An error occurred invoking '{toolName}': {exception.Message}" }],
            };
        }
    }
}
