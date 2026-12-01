using JoinRpg.Common.Telegram;

namespace JoinRpg.Services.Advertisement.Sending;

internal static class TelegramSendResultMapper
{
    public static SendingResult ToSendingResult(TelegramSendResult result) => result switch
    {
        TelegramSendSucceeded => SendingResult.Success(),
        TelegramSendDisabled => SendingResult.Skipped(),
        TelegramSendFailed failed => failed.Error.Kind switch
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
                => SendingResult.CommonFailure() with { RetryAfter = failed.Error.RetryAfter },
            _ => throw new ArgumentOutOfRangeException(nameof(result), failed.Error.Kind, "Unknown Telegram error kind."),
        },
        _ => throw new ArgumentOutOfRangeException(nameof(result)),
    };
}
