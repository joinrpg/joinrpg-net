using System.Net;
using Microsoft.Extensions.Logging;
using Telegram.Bot;

namespace JoinRpg.Common.Telegram;

internal static class TelegramHttpClientFactory
{
    public const string HttpClientName = "JoinRpg.Common.Telegram";

    /// <summary>Клиент Bot API без собственных повторов; <c>null</c>, если интеграция выключена.</summary>
    public static TelegramBotClient? CreateBotClient(TelegramBotOptions options, IHttpClientFactory httpClientFactory)
    {
        if (!options.IsEnabled)
        {
            return null;
        }

        var botId = options.BotId?.Value
            ?? throw new InvalidOperationException("Telegram BotId must be configured when the bot is enabled.");
        var clientOptions = new TelegramBotClientOptions($"{botId}:{options.BotSecret}")
        {
            RetryCount = 0,
        };
        return new TelegramBotClient(clientOptions, httpClientFactory.CreateClient(HttpClientName));
    }

    public static HttpClientHandler CreateHandler(TelegramProxyOptions? options, ILogger? logger = null)
    {
        var handler = new HttpClientHandler();
        if (options is null)
        {
            return handler;
        }

        logger?.LogInformation(
            "Configuring Telegram proxy {ProxyAddress} with user {ProxyUsername}",
            options.Address,
            options.Username);

        var webProxy = new WebProxy(new Uri(options.Address));
        if (!string.IsNullOrEmpty(options.Username))
        {
            webProxy.Credentials = new NetworkCredential(options.Username, options.Password);
        }

        handler.Proxy = webProxy;
        handler.UseProxy = true;
        return handler;
    }
}
