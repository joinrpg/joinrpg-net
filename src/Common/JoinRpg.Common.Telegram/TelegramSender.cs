using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Telegram.Bot;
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
        client = TelegramHttpClientFactory.CreateBotClient(options.Value, httpClientFactory);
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
            return await TelegramErrorMapper.ExecuteAsync<TelegramSendResult>(
                async () =>
                {
                    var response = await client.SendMessage(
                        new ChatId(message.Target.ChatId.Value),
                        message.Text,
                        parseMode,
                        linkPreviewOptions: message.DisableLinkPreview ? LinkPreviewOptions.Disabled : null,
                        messageThreadId: message.Target.MessageThreadId?.Value,
                        cancellationToken: cancellationToken);
                    return new TelegramSendSucceeded(response.MessageId);
                },
                Failure,
                cancellationToken);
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
