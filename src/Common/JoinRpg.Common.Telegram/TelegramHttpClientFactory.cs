using System.Net;
using Microsoft.Extensions.Logging;

namespace JoinRpg.Common.Telegram;

public static class TelegramHttpClientFactory
{
    internal const string HttpClientName = "JoinRpg.Common.Telegram";

    public static HttpClient? Create(TelegramProxyOptions? options)
    {
        if (options is null)
        {
            return null;
        }

        return new HttpClient(CreateHandler(options));
    }

    internal static HttpClientHandler CreateHandler(TelegramProxyOptions? options, ILogger? logger = null)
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
