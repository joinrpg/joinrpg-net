using System.Collections.Concurrent;
using JoinRpg.DomainTypes;
using Microsoft.Extensions.Logging;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace JoinRpg.Mcp.Test;

/// <summary>
/// Уровень записи об отказе (#6896) — через настоящие сервер и клиент SDK: ERROR пишет он сам.
/// </summary>
public class McpRefusalLoggingTests
{
    [Theory]
    [InlineData("refuse", "Нельзя: 1", "Нельзя: 1")]
    [InlineData("accept_id", 1, "Ожидается id вида ClaimId(1-2)")]
    public async Task Refusal_IsLoggedAsInformation(string tool, object id, string refusal)
    {
        var (result, log) = await CallAsync(tool, id, withRefusalLogging: true);

        result.IsError.ShouldBe(true);
        TextOf(result).ShouldContain(refusal);

        log.ShouldNotContain(entry => entry.Level >= LogLevel.Warning);
        var record = log.Where(entry => entry.Message.Contains(refusal)).ShouldHaveSingleItem();
        record.Level.ShouldBe(LogLevel.Information);
        record.Message.ShouldContain(tool);
        record.Exception.ShouldBeNull();
    }

    /// <summary>За таким отказом может стоять ошибка в нашем коде.</summary>
    [Fact]
    public async Task RefusalWithCause_IsLoggedAsWarningWithException()
    {
        var (_, log) = await CallAsync("refuse_with_cause", "Нельзя: 1", withRefusalLogging: true);

        var record = log.Where(entry => entry.Level >= LogLevel.Warning).ShouldHaveSingleItem();
        record.Level.ShouldBe(LogLevel.Warning);
        record.Message.ShouldContain("Нельзя: 1");
        record.Exception.ShouldBeOfType<ArgumentException>();
    }

    /// <summary>Текст ответа повторяет SDK: если тот его поменяет, тест напомнит.</summary>
    [Theory]
    [InlineData("refuse", "Нельзя: 1")]
    [InlineData("refuse_with_cause", "Нельзя: 1")]
    [InlineData("accept_id", 1)]
    public async Task Refusal_ReachesClientExactlyAsFromSdk(string tool, object id)
    {
        var (expected, _) = await CallAsync(tool, id, withRefusalLogging: false);
        var (actual, _) = await CallAsync(tool, id, withRefusalLogging: true);

        actual.IsError.ShouldBe(expected.IsError);
        TextOf(actual).ShouldBe(TextOf(expected));
    }

    [Fact]
    public async Task UnexpectedException_StaysError()
    {
        var (result, log) = await CallAsync("crash", "секрет", withRefusalLogging: true);

        result.IsError.ShouldBe(true);
        TextOf(result).ShouldNotContain("секрет");
        log.Where(entry => entry.Level == LogLevel.Error).ShouldHaveSingleItem()
            .Exception.ShouldBeOfType<InvalidOperationException>();
    }

    [Fact]
    public async Task ProtocolException_StaysProtocolError()
    {
        var exception = await Should.ThrowAsync<McpProtocolException>(
            () => CallAsync("break_protocol", "x", withRefusalLogging: true));

        exception.ErrorCode.ShouldBe(McpErrorCode.InvalidParams);
    }

    private static async Task<(CallToolResult Result, IReadOnlyCollection<LogEntry> Log)> CallAsync(
        string tool, object id, bool withRefusalLogging)
    {
        using var loggerProvider = new CapturingLoggerProvider();
        CallToolResult result;

        // Лог читаем после закрытия соединения: SDK может дописать его уже после ответа.
        await using (var connection = await McpTestConnection.OpenAsync(
            server =>
            {
                server.WithJoinTools<RefusingTools>();
                if (withRefusalLogging)
                {
                    server.WithRefusalLogging();
                }
            },
            loggerProvider))
        {
            result = await connection.Client.CallToolAsync(tool, new Dictionary<string, object?> { ["id"] = id });
        }

        return (result, loggerProvider.Entries);
    }

    private static string TextOf(CallToolResult result)
        => string.Concat(result.Content.OfType<TextContentBlock>().Select(block => block.Text));

    [McpServerToolType]
    internal sealed class RefusingTools
    {
        [McpServerTool(Name = "refuse")]
        public Task<string> Refuse(string id) => throw new McpException(id);

        [McpServerTool(Name = "refuse_with_cause")]
        public string RefuseWithCause(string id) => throw new McpException(id, new ArgumentException("причина"));

        [McpServerTool(Name = "accept_id")]
        public ClaimIdentification AcceptId(ClaimIdentification id) => id;

        [McpServerTool(Name = "crash")]
        public string Crash(string id) => throw new InvalidOperationException(id);

        [McpServerTool(Name = "break_protocol")]
        public string BreakProtocol(string id) => throw new McpProtocolException(id, McpErrorCode.InvalidParams);
    }

    private sealed record LogEntry(LogLevel Level, string Message, Exception? Exception);

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        public ConcurrentQueue<LogEntry> Entries { get; } = [];

        public ILogger CreateLogger(string categoryName) => new CapturingLogger(Entries);

        public void Dispose() { }

        private sealed class CapturingLogger(ConcurrentQueue<LogEntry> entries) : ILogger
        {
            IDisposable? ILogger.BeginScope<TState>(TState state) => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state,
                Exception? exception, Func<TState, Exception?, string> formatter)
                => entries.Enqueue(new LogEntry(logLevel, formatter(state, exception), exception));
        }
    }
}
