using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JoinRpg.Common.Telegram;

/// <summary>
/// Единственная точка получения сервисов бота: сами сервисы в DI не регистрируются,
/// чтобы потребитель не мог обойти выбор бота по <c>botKey</c>.
/// </summary>
internal sealed class TelegramServiceFactory(
    IOptions<TelegramBotOptions> options,
    IHttpClientFactory httpClientFactory,
    ILoggerFactory loggerFactory) : ITelegramServiceFactory
{
    public ITelegramSender GetSender(string? botKey = null)
    {
        EnsureDefaultBot(botKey);
        return new TelegramSender(options, httpClientFactory, loggerFactory.CreateLogger<TelegramSender>());
    }

    public ITelegramBotInfoProvider GetBotInfo(string? botKey = null)
    {
        EnsureDefaultBot(botKey);
        return new TelegramBotInfoProvider(options, httpClientFactory);
    }

    private void EnsureDefaultBot(string? botKey)
    {
        if (!string.IsNullOrEmpty(botKey)
            && !string.Equals(botKey, options.Value.BotKey, StringComparison.Ordinal))
        {
            throw new ArgumentException("The requested Telegram bot key does not match the configured default bot.", nameof(botKey));
        }
    }
}
