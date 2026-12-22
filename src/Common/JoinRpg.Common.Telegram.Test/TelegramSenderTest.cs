using System.Diagnostics.Metrics;
using System.Net;
using System.Text.Json;
using JoinRpg.Common.PrimitiveTypes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace JoinRpg.Common.Telegram.Test;

public class TelegramSenderTest
{
    private const long ChatId = 123456789;
    private const string MessageText = "<b>raw</b>& text";

    [Theory]
    [InlineData(TelegramTextFormat.PlainText, null)]
    [InlineData(TelegramTextFormat.Html, "Html")]
    [InlineData(TelegramTextFormat.MarkdownV2, "MarkdownV2")]
    public async Task SendAsync_WithFormat_SendsExactBotApiRequest(
        TelegramTextFormat format,
        string? expectedParseMode)
    {
        var handler = CreateSuccessHandler();
        var sender = CreateSender(handler);
        var message = new TelegramOutgoingMessage(new TelegramChatId(ChatId), MessageText, format);

        var result = await sender.SendAsync(message);

        result.ShouldBe(new TelegramSendSucceeded(456));
        var request = handler.Requests.ShouldHaveSingleItem();
        request.Method.ShouldBe(HttpMethod.Post);
        request.RequestUri.ShouldNotBeNull().AbsolutePath.ShouldBe("/bot123:bot-secret/sendMessage");
        using var json = JsonDocument.Parse(request.Content.ShouldNotBeNull());
        var root = json.RootElement;
        root.GetProperty("chat_id").GetInt64().ShouldBe(ChatId);
        root.GetProperty("text").GetString().ShouldBe(MessageText);
        if (expectedParseMode is null)
        {
            root.TryGetProperty("parse_mode", out _).ShouldBeFalse();
        }
        else
        {
            root.GetProperty("parse_mode").GetString().ShouldBe(expectedParseMode);
        }
        root.GetProperty("link_preview_options").GetProperty("is_disabled").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public async Task SendAsync_WithLinkPreviewEnabled_OmitsLinkPreviewOptions()
    {
        var handler = CreateSuccessHandler();
        var sender = CreateSender(handler);
        var message = new TelegramOutgoingMessage(new TelegramChatId(ChatId), MessageText, TelegramTextFormat.PlainText)
        {
            DisableLinkPreview = false,
        };

        _ = await sender.SendAsync(message);

        var request = handler.Requests.ShouldHaveSingleItem();
        using var json = JsonDocument.Parse(request.Content.ShouldNotBeNull());
        json.RootElement.TryGetProperty("link_preview_options", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task SendAsync_WithMessageThreadId_SendsItToTopic()
    {
        var handler = CreateSuccessHandler();
        var sender = CreateSender(handler);
        var message = new TelegramOutgoingMessage(
            new TelegramSendTarget(new TelegramChatId(ChatId), new TelegramMessageThreadId(42)),
            MessageText,
            TelegramTextFormat.PlainText);

        _ = await sender.SendAsync(message);

        var request = handler.Requests.ShouldHaveSingleItem();
        using var json = JsonDocument.Parse(request.Content.ShouldNotBeNull());
        json.RootElement.GetProperty("message_thread_id").GetInt32().ShouldBe(42);
    }

    [Fact]
    public async Task SendAsync_WithoutMessageThreadId_OmitsIt()
    {
        var handler = CreateSuccessHandler();
        var sender = CreateSender(handler);
        var message = new TelegramOutgoingMessage(new TelegramChatId(ChatId), MessageText, TelegramTextFormat.PlainText);

        _ = await sender.SendAsync(message);

        var request = handler.Requests.ShouldHaveSingleItem();
        using var json = JsonDocument.Parse(request.Content.ShouldNotBeNull());
        json.RootElement.TryGetProperty("message_thread_id", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task SendAsync_WithLongHtml_SendsTextWithoutSanitizingOrTruncating()
    {
        var text = "<unsupported>" + new string('x', 5000) + "</unsupported>";
        var handler = CreateSuccessHandler();
        var sender = CreateSender(handler);
        var message = new TelegramOutgoingMessage(new TelegramChatId(ChatId), text, TelegramTextFormat.Html);

        _ = await sender.SendAsync(message);

        var request = handler.Requests.ShouldHaveSingleItem();
        using var json = JsonDocument.Parse(request.Content.ShouldNotBeNull());
        json.RootElement.GetProperty("text").GetString().ShouldBe(text);
    }

    [Fact]
    public async Task SendAsync_WhenDisabled_ReturnsDisabledWithoutHttpRequest()
    {
        var handler = CreateSuccessHandler();
        var sender = CreateSender(handler, new TelegramBotOptions { Enabled = false });

        var result = await sender.SendAsync(CreateMessage());

        result.ShouldBe(new TelegramSendDisabled());
        handler.Requests.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendAsync_WithNullMessage_ThrowsBeforeDisabledCheck(bool enabled)
    {
        var handler = CreateSuccessHandler();
        var options = enabled
            ? new TelegramBotOptions { BotId = new TelegramChatId(123), BotSecret = "bot-secret" }
            : new TelegramBotOptions { Enabled = false };
        var sender = CreateSender(handler, options);

        _ = await Should.ThrowAsync<ArgumentNullException>(() => sender.SendAsync(null!));

        handler.Requests.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendAsync_WithUndefinedFormat_ThrowsBeforeDisabledCheck(bool enabled)
    {
        var handler = CreateSuccessHandler();
        var options = enabled
            ? new TelegramBotOptions { BotId = new TelegramChatId(123), BotSecret = "bot-secret" }
            : new TelegramBotOptions { Enabled = false };
        var sender = CreateSender(handler, options);
        var message = new TelegramOutgoingMessage(
            new TelegramChatId(ChatId),
            MessageText,
            (TelegramTextFormat)int.MaxValue);

        _ = await Should.ThrowAsync<ArgumentOutOfRangeException>(() => sender.SendAsync(message));

        handler.Requests.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(400, TelegramErrorKind.InvalidMessage)]
    [InlineData(401, TelegramErrorKind.AuthenticationFailed)]
    [InlineData(403, TelegramErrorKind.Forbidden)]
    [InlineData(429, TelegramErrorKind.RateLimited)]
    [InlineData(500, TelegramErrorKind.TemporaryUnavailable)]
    [InlineData(502, TelegramErrorKind.TemporaryUnavailable)]
    public async Task SendAsync_WithNonJsonErrorResponse_ClassifiesByHttpStatus(
        int statusCode,
        TelegramErrorKind expectedKind)
    {
        var handler = new TelegramBotApiTestHandler((_, _) => Task.FromResult(
            new HttpResponseMessage((HttpStatusCode)statusCode)
            {
                Content = new StringContent("<html>Proxy response</html>"),
            }));
        var sender = CreateSender(handler);

        var result = await sender.SendAsync(CreateMessage());

        var error = result.ShouldBeOfType<TelegramSendFailed>().Error;
        error.Kind.ShouldBe(expectedKind);
        error.HttpStatusCode.ShouldBe(statusCode);
        error.TelegramErrorCode.ShouldBeNull();
        error.RetryAfter.ShouldBeNull();
        handler.Requests.ShouldHaveSingleItem();
    }

    [Theory]
    [InlineData(400, "Bad Request: chat not found", TelegramErrorKind.ChatNotFound)]
    [InlineData(400, "Bad Request: CHAT NOT FOUND", TelegramErrorKind.ChatNotFound)]
    [InlineData(403, "Forbidden: bot was blocked by the user", TelegramErrorKind.RecipientBlocked)]
    [InlineData(403, "Forbidden: BOT WAS BLOCKED BY THE USER", TelegramErrorKind.RecipientBlocked)]
    [InlineData(403, "Forbidden: user is deactivated", TelegramErrorKind.Forbidden)]
    [InlineData(400, "Bad Request: can't parse entities", TelegramErrorKind.InvalidMessage)]
    [InlineData(401, "Unauthorized", TelegramErrorKind.AuthenticationFailed)]
    [InlineData(500, "Internal Server Error", TelegramErrorKind.TemporaryUnavailable)]
    [InlineData(409, "Conflict: unknown response", TelegramErrorKind.Unknown)]
    public async Task SendAsync_WithBotApiError_ReturnsClassifiedFailureAfterOneRequest(
        int errorCode,
        string description,
        TelegramErrorKind expectedKind)
    {
        var handler = new TelegramBotApiTestHandler(
            (HttpStatusCode)errorCode,
            ErrorJson(errorCode, description));
        var sender = CreateSender(handler);

        var result = await sender.SendAsync(CreateMessage());

        var failure = result.ShouldBeOfType<TelegramSendFailed>();
        failure.Error.Kind.ShouldBe(expectedKind);
        failure.Error.HttpStatusCode.ShouldBe(errorCode);
        failure.Error.TelegramErrorCode.ShouldBe(errorCode);
        failure.Error.Description.ShouldBe(description);
        failure.Error.RetryAfter.ShouldBeNull();
        handler.Requests.Count.ShouldBe(1);
    }

    [Fact]
    public async Task SendAsync_WithRateLimit_ReturnsRetryAfterAfterOneRequest()
    {
        var handler = new TelegramBotApiTestHandler(
            HttpStatusCode.TooManyRequests,
            """{"ok":false,"error_code":429,"description":"Too Many Requests: retry after 7","parameters":{"retry_after":7}}""");
        var sender = CreateSender(handler);

        var result = await sender.SendAsync(CreateMessage());

        var failure = result.ShouldBeOfType<TelegramSendFailed>();
        failure.Error.Kind.ShouldBe(TelegramErrorKind.RateLimited);
        failure.Error.HttpStatusCode.ShouldBe(429);
        failure.Error.TelegramErrorCode.ShouldBe(429);
        failure.Error.Description.ShouldBe("Too Many Requests: retry after 7");
        failure.Error.RetryAfter.ShouldBe(TimeSpan.FromSeconds(7));
        handler.Requests.Count.ShouldBe(1);
    }

    [Theory]
    [InlineData("network")]
    [InlineData("timeout")]
    public async Task SendAsync_WithTransportFailure_ReturnsTemporaryUnavailableAfterOneRequest(string failureKind)
    {
        Exception exception = failureKind == "network"
            ? new HttpRequestException("Network is unavailable")
            : new TimeoutException("Request timed out");
        var handler = new TelegramBotApiTestHandler(exception);
        var sender = CreateSender(handler);

        var result = await sender.SendAsync(CreateMessage());

        var failure = result.ShouldBeOfType<TelegramSendFailed>();
        failure.Error.Kind.ShouldBe(TelegramErrorKind.TemporaryUnavailable);
        failure.Error.HttpStatusCode.ShouldBeNull();
        failure.Error.TelegramErrorCode.ShouldBeNull();
        failure.Error.Description.ShouldBe(exception.Message);
        handler.Requests.Count.ShouldBe(1);
    }

    [Fact]
    public async Task SendAsync_WithHttpClientTimeoutAndLiveCallerToken_ReturnsTemporaryUnavailableAfterOneRequest()
    {
        var handler = CreatePendingHandler();
        using var callerCancellation = new CancellationTokenSource();
        var sender = CreateSender(handler, timeout: TimeSpan.FromMilliseconds(100));

        var result = await sender.SendAsync(CreateMessage(), callerCancellation.Token);

        var failure = result.ShouldBeOfType<TelegramSendFailed>();
        failure.Error.Kind.ShouldBe(TelegramErrorKind.TemporaryUnavailable);
        callerCancellation.IsCancellationRequested.ShouldBeFalse();
        handler.Requests.Count.ShouldBe(1);
    }

    [Fact]
    public async Task SendAsync_WithCallerCancellation_PropagatesOperationCanceledException()
    {
        var handler = CreatePendingHandler();
        using var callerCancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        var sender = CreateSender(handler, timeout: TimeSpan.FromSeconds(10));

        _ = await Should.ThrowAsync<OperationCanceledException>(
            () => sender.SendAsync(CreateMessage(), callerCancellation.Token));

        callerCancellation.IsCancellationRequested.ShouldBeTrue();
        handler.Requests.Count.ShouldBe(1);
    }

    [Fact]
    public async Task SendAsync_WithUnexpectedException_PropagatesIt()
    {
        var exception = new InvalidOperationException("Programming error");
        var handler = new TelegramBotApiTestHandler(exception);
        var sender = CreateSender(handler);

        var actual = await Should.ThrowAsync<InvalidOperationException>(() => sender.SendAsync(CreateMessage()));

        actual.ShouldBeSameAs(exception);
        handler.Requests.Count.ShouldBe(1);
    }

    [Fact]
    public async Task SendAsync_WithBotApiError_LogsNoMessageTextOrSecrets()
    {
        const string botSecret = "bot-secret";
        const string proxyPassword = "proxy-password";
        var description = $"Bad Request: {MessageText} {botSecret} {proxyPassword}";
        var handler = new TelegramBotApiTestHandler(HttpStatusCode.BadRequest, ErrorJson(400, description));
        var logger = new ListLogger<TelegramSender>();
        var sender = CreateSender(
            handler,
            new TelegramBotOptions { BotId = new TelegramChatId(123), BotSecret = botSecret },
            logger);

        _ = await sender.SendAsync(CreateMessage());

        var logs = string.Join('\n', logger.Messages);
        logs.ShouldNotContain(MessageText);
        logs.ShouldNotContain(botSecret);
        logs.ShouldNotContain(proxyPassword);
        logs.ShouldNotContain($"123:{botSecret}");
    }

    [Fact]
    public async Task SendAsync_WithBotApiError_RecordsDurationAndLowCardinalityErrorMetric()
    {
        // Meter статический и общий для всей сборки: тесты других классов идут параллельно
        // и тоже пишут в него. Слушатель видит все измерения процесса, поэтому берём только
        // те, что записаны в асинхронном потоке этого теста — его метит AsyncLocal.
        var measurements = new List<MetricMeasurement>();
        var currentTest = new AsyncLocal<bool> { Value = true };
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (instrument.Meter.Name == TelegramDiagnostics.MeterName
                && instrument.Name is "telegram.send_duration_ms" or "telegram.send_errors")
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<double>((instrument, value, tags, _) =>
        {
            if (currentTest.Value)
            {
                measurements.Add(new MetricMeasurement(instrument.Name, value, tags.ToArray()));
            }
        });
        listener.SetMeasurementEventCallback<int>((instrument, value, tags, _) =>
        {
            if (currentTest.Value)
            {
                measurements.Add(new MetricMeasurement(instrument.Name, value, tags.ToArray()));
            }
        });
        listener.Start();
        var handler = new TelegramBotApiTestHandler(
            HttpStatusCode.BadRequest,
            ErrorJson(400, "Bad Request: chat not found"));
        var sender = CreateSender(handler);

        _ = await sender.SendAsync(CreateMessage());

        var duration = measurements.Where(x => x.Name == "telegram.send_duration_ms").ShouldHaveSingleItem();
        duration.Value.ShouldBeGreaterThanOrEqualTo(0);
        duration.Tags.ShouldBeEmpty();
        var error = measurements.Where(x => x.Name == "telegram.send_errors").ShouldHaveSingleItem();
        var tag = error.Tags.ShouldHaveSingleItem();
        tag.Key.ShouldBe("error_kind");
        tag.Value.ShouldBe(nameof(TelegramErrorKind.ChatNotFound));
    }

    [Fact]
    public async Task AddJoinRpgTelegram_RegistersRealSenderAndDoesNotLogTokenOrMessageText()
    {
        const string botSecret = "bot-secret";
        const string proxyPassword = "proxy-password";
        using var loggerProvider = new ListLoggerProvider();
        var handler = CreateSuccessHandler();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Telegram:BotId"] = "123",
            ["Telegram:BotSecret"] = botSecret,
            ["Telegram:Proxy:Address"] = "http://proxy.example.com:8080",
            ["Telegram:Proxy:Username"] = "proxy-user",
            ["Telegram:Proxy:Password"] = proxyPassword,
        }).Build();
        var services = new ServiceCollection()
            .AddLogging(builder => builder.AddProvider(loggerProvider))
            .AddJoinRpgTelegram(configuration);
        _ = services.AddHttpClient(TelegramHttpClientFactory.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => handler);
        using var provider = services.BuildServiceProvider();
        var sender = provider.GetRequiredService<ITelegramServiceFactory>().GetSender();

        var result = await sender.SendAsync(CreateMessage());

        sender.ShouldBeOfType<TelegramSender>();
        result.ShouldBe(new TelegramSendSucceeded(456));
        handler.Requests.Count.ShouldBe(1);
        var logs = string.Join('\n', loggerProvider.Messages);
        logs.ShouldNotContain(MessageText);
        logs.ShouldNotContain(botSecret);
        logs.ShouldNotContain(proxyPassword);
        logs.ShouldNotContain($"123:{botSecret}");
    }

    private static TelegramOutgoingMessage CreateMessage()
        => new(new TelegramChatId(ChatId), MessageText, TelegramTextFormat.Html);

    private static TelegramBotApiTestHandler CreateSuccessHandler()
        => new(
            HttpStatusCode.OK,
            JsonSerializer.Serialize(new
            {
                ok = true,
                result = new
                {
                    message_id = 456,
                    date = 1700000000,
                    chat = new { id = ChatId, type = "private" },
                },
            }));

    private static TelegramBotApiTestHandler CreatePendingHandler()
        => new(async cancellationToken =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return TelegramBotApiTestHandler.CreateJsonResponse(
                HttpStatusCode.OK,
                """{"ok":true,"result":{"message_id":456,"date":1700000000,"chat":{"id":123456789,"type":"private"}}}""");
        });

    private static string ErrorJson(int errorCode, string description)
        => JsonSerializer.Serialize(new
        {
            ok = false,
            error_code = errorCode,
            description,
        });

    private static TelegramSender CreateSender(
        TelegramBotApiTestHandler handler,
        TelegramBotOptions? options = null,
        ILogger<TelegramSender>? logger = null,
        TimeSpan? timeout = null)
    {
        var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://api.telegram.org"),
            Timeout = timeout ?? TimeSpan.FromSeconds(10),
        };
        return new TelegramSender(
            Options.Create(options ?? new TelegramBotOptions { BotId = new TelegramChatId(123), BotSecret = "bot-secret" }),
            new SingleHttpClientFactory(httpClient),
            logger ?? NullLogger<TelegramSender>.Instance);
    }

    private sealed class SingleHttpClientFactory(HttpClient httpClient) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name)
        {
            name.ShouldBe(TelegramHttpClientFactory.HttpClientName);
            return httpClient;
        }
    }

    private sealed record MetricMeasurement(
        string Name,
        double Value,
        KeyValuePair<string, object?>[] Tags);

    private class ListLogger<T> : ILogger<T>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
            => Messages.Add(formatter(state, exception) + "\n" + exception);
    }

    private sealed class ListLoggerProvider : ListLogger<object>, ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => this;

        public void Dispose()
        {
        }
    }
}
