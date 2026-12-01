using System.Runtime.ExceptionServices;
using Microsoft.Extensions.Options;
using Telegram.Bot;
using Telegram.Bot.Exceptions;

namespace JoinRpg.Common.Telegram;

internal sealed class TelegramBotInfoProvider : ITelegramBotInfoProvider
{
    private readonly TelegramBotClient? client;

    public TelegramBotInfoProvider(
        IOptions<TelegramBotOptions> options,
        IHttpClientFactory httpClientFactory)
    {
        if (options.Value.IsEnabled)
        {
            var httpClient = httpClientFactory.CreateClient(TelegramHttpClientFactory.HttpClientName);
            var clientOptions = new TelegramBotClientOptions($"{options.Value.BotId}:{options.Value.BotSecret}")
            {
                RetryCount = 0,
            };
            client = new TelegramBotClient(clientOptions, httpClient);
        }
    }

    public async Task<TelegramBotInfoResult> GetMeAsync(CancellationToken cancellationToken = default)
    {
        if (client is null)
        {
            return new TelegramBotInfoDisabled();
        }

        try
        {
            var user = await client.GetMe(cancellationToken);
            var username = user.Username
                ?? throw new InvalidOperationException("Telegram getMe response did not contain bot username.");
            return new TelegramBotInfoSucceeded(new TelegramBotInfo(user.Id, username));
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
    }

    private static TelegramBotInfoFailed Failure(TelegramError error) => new(error);
}
