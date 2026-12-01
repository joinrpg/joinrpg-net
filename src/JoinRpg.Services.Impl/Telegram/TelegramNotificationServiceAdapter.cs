using JoinRpg.Common.Telegram;
using JoinRpg.Services.Interfaces.Notification;

namespace JoinRpg.Services.Impl.Telegram;

[Obsolete("Use JoinRpg.Common.Telegram.ITelegramSender; adapter will be removed next iteration")]
internal sealed class TelegramNotificationServiceAdapter(
    ITelegramSender sender,
    ITelegramBotInfoProvider botInfoProvider,
    ITelegramHtmlPreparer htmlPreparer) : ITelegramNotificationService
{
    public async Task<SendingResult> SendTelegramNotification(TelegramChatId chatId, TelegramHtmlString contents)
    {
        var prepared = htmlPreparer.Prepare(contents.Contents);
        var result = await sender.SendAsync(
            new TelegramOutgoingMessage(chatId, prepared.Contents, TelegramTextFormat.Html));

        return result switch
        {
            TelegramSendSucceeded => SendingResult.Success(),
            TelegramSendDisabled => SendingResult.Skipped(),
            TelegramSendFailed failed => MapFailure(failed.Error),
            _ => throw new ArgumentOutOfRangeException(nameof(result)),
        };
    }

    public async Task<string?> GetMyUserName(CancellationToken cancellationToken)
        => await botInfoProvider.GetMeAsync(cancellationToken) switch
        {
            TelegramBotInfoSucceeded succeeded => succeeded.BotInfo.Username,
            TelegramBotInfoDisabled => null,
            TelegramBotInfoFailed failed => throw new InvalidOperationException(
                $"Telegram getMe failed: {failed.Error.Description ?? failed.Error.Kind.ToString()}"),
            _ => throw new ArgumentOutOfRangeException(),
        };

    private static SendingResult MapFailure(TelegramError error) => error.Kind switch
    {
        TelegramErrorKind.RecipientBlocked
            or TelegramErrorKind.ChatNotFound
            or TelegramErrorKind.Forbidden
            or TelegramErrorKind.InvalidMessage
            => SendingResult.PermanentUserFailure(),
        TelegramErrorKind.RateLimited
            or TelegramErrorKind.TemporaryUnavailable
            or TelegramErrorKind.AuthenticationFailed
            or TelegramErrorKind.Unknown
            => SendingResult.CommonFailure() with { RetryAfter = error.RetryAfter },
        _ => throw new ArgumentOutOfRangeException(nameof(error), error.Kind, "Unknown Telegram error kind."),
    };
}

[Obsolete("Use JoinRpg.Common.Telegram.ITelegramServiceFactory; adapter will be removed next iteration")]
internal sealed class TelegramNotificationServiceFactoryAdapter(
    ITelegramServiceFactory telegramServiceFactory,
    ITelegramHtmlPreparer htmlPreparer) : ITelegramNotificationServiceFactory
{
    public ITelegramNotificationService GetService(string? botKey)
        => new TelegramNotificationServiceAdapter(
            telegramServiceFactory.GetSender(botKey),
            telegramServiceFactory.GetBotInfo(botKey),
            htmlPreparer);
}
