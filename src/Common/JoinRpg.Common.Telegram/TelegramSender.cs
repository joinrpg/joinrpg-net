using System.Diagnostics;
using System.Runtime.ExceptionServices;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace JoinRpg.Common.Telegram;

internal sealed class TelegramSender : ITelegramSender
{
    private readonly TelegramBotClient? client;
    private readonly ILogger<TelegramSender> logger;

    public TelegramSender(
        IOptions<TelegramBotOptions> options,
        IHttpClientFactory httpClientFactory,
        ILogger<TelegramSender> logger)
    {
        this.logger = logger;
        if (options.Value.IsEnabled)
        {
            var httpClient = httpClientFactory.CreateClient(TelegramHttpClientFactory.HttpClientName);
            var clientOptions = new TelegramBotClientOptions($"{options.Value.BotId?.Value}:{options.Value.BotSecret}")
            {
                RetryCount = 0,
            };
            client = new TelegramBotClient(clientOptions, httpClient);
        }
    }

    public async Task<TelegramSendResult> SendAsync(
        TelegramOutgoingMessage message,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        var parseMode = GetParseMode(message.Format);
        if (client is null)
        {
            return new TelegramSendDisabled();
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var response = await client.SendMessage(
                new ChatId(message.ChatId.Value),
                message.Text,
                parseMode,
                linkPreviewOptions: message.DisableLinkPreview ? LinkPreviewOptions.Disabled : null,
                cancellationToken: cancellationToken);
            return new TelegramSendSucceeded(response.MessageId);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException exception)
        {
            return Failure(TelegramErrorMapper.FromTransportException(exception));
        }
        catch (ApiRequestException exception)
        {
            return Failure(TelegramErrorMapper.FromApiException(exception));
        }
        catch (RequestException exception) when (
            exception.InnerException is OperationCanceledException && cancellationToken.IsCancellationRequested)
        {
            ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
            throw;
        }
        catch (RequestException exception) when (
            exception.InnerException is OperationCanceledException or HttpRequestException or TimeoutException)
        {
            return Failure(TelegramErrorMapper.FromTransportException(exception.InnerException));
        }
        catch (RequestException exception) when (exception.HttpStatusCode is null && exception.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
            throw;
        }
        catch (RequestException exception)
        {
            return Failure(TelegramErrorMapper.FromRequestException(exception));
        }
        catch (Exception exception) when (exception is HttpRequestException or TimeoutException)
        {
            return Failure(TelegramErrorMapper.FromTransportException(exception));
        }
        finally
        {
            stopwatch.Stop();
            TelegramTelemetry.RecordDuration(stopwatch);
        }
    }

    private TelegramSendFailed Failure(TelegramError error)
    {
        TelegramTelemetry.RecordError(error.Kind);
        logger.LogWarning(
            "Telegram send failed with {TelegramErrorKind}. HTTP status={TelegramHttpStatusCode}, Telegram error={TelegramErrorCode}",
            error.Kind,
            error.HttpStatusCode,
            error.TelegramErrorCode);
        return new TelegramSendFailed(error);
    }

    private static ParseMode GetParseMode(TelegramTextFormat format) => format switch
    {
        TelegramTextFormat.PlainText => ParseMode.None,
        TelegramTextFormat.Html => ParseMode.Html,
        TelegramTextFormat.MarkdownV2 => ParseMode.MarkdownV2,
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, "Unknown Telegram text format."),
    };
}
