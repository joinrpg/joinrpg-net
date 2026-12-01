using Telegram.Bot.Exceptions;

namespace JoinRpg.Common.Telegram;

internal static class TelegramErrorMapper
{
    internal static bool IsMembershipError(ApiRequestException exception) => exception.ErrorCode is 400 or 403;

    internal static TelegramError FromApiException(ApiRequestException exception)
    {
        var kind = exception.ErrorCode switch
        {
            400 when exception.Message.Contains("chat not found", StringComparison.OrdinalIgnoreCase)
                => TelegramErrorKind.ChatNotFound,
            403 when exception.Message.Contains("bot was blocked by the user", StringComparison.OrdinalIgnoreCase)
                => TelegramErrorKind.RecipientBlocked,
            _ => FromStatusCode(exception.ErrorCode),
        };
        TimeSpan? retryAfter = exception.Parameters?.RetryAfter is { } retryAfterSeconds
            ? TimeSpan.FromSeconds(retryAfterSeconds)
            : null;

        return new TelegramError(
            kind,
            exception.ErrorCode,
            exception.ErrorCode,
            exception.Message,
            retryAfter);
    }

    internal static TelegramError FromRequestException(RequestException exception)
    {
        var statusCode = (int?)exception.HttpStatusCode;
        var kind = FromStatusCode(statusCode);
        return new TelegramError(kind, statusCode, null, exception.Message, null);
    }

    private static TelegramErrorKind FromStatusCode(int? statusCode) => statusCode switch
    {
        400 => TelegramErrorKind.InvalidMessage,
        401 => TelegramErrorKind.AuthenticationFailed,
        403 => TelegramErrorKind.Forbidden,
        429 => TelegramErrorKind.RateLimited,
        >= 500 and <= 599 => TelegramErrorKind.TemporaryUnavailable,
        _ => TelegramErrorKind.Unknown,
    };

    internal static TelegramError FromTransportException(Exception exception)
        => new(
            TelegramErrorKind.TemporaryUnavailable,
            HttpStatusCode: null,
            TelegramErrorCode: null,
            exception.Message,
            RetryAfter: null);
}
