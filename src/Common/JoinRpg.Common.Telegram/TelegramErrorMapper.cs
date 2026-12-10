using System.Runtime.ExceptionServices;
using Telegram.Bot.Exceptions;

namespace JoinRpg.Common.Telegram;

internal static class TelegramErrorMapper
{
    /// <summary>
    /// Выполняет запрос к Bot API и превращает ожидаемые ошибки Telegram и транспорта в <paramref name="onFailure"/>.
    /// Отмена токеном вызывающего и неожиданные исключения пробрасываются.
    /// </summary>
    internal static async Task<T> ExecuteAsync<T>(
        Func<Task<T>> request,
        Func<TelegramError, T> onFailure,
        CancellationToken cancellationToken)
    {
        try
        {
            return await request();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException exception)
        {
            return onFailure(FromTransportException(exception));
        }
        catch (ApiRequestException exception)
        {
            return onFailure(FromApiException(exception));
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
            return onFailure(FromTransportException(exception.InnerException));
        }
        catch (RequestException exception) when (exception.HttpStatusCode is null && exception.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
            throw;
        }
        catch (RequestException exception)
        {
            return onFailure(FromRequestException(exception));
        }
        catch (Exception exception) when (exception is HttpRequestException or TimeoutException)
        {
            return onFailure(FromTransportException(exception));
        }
    }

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
