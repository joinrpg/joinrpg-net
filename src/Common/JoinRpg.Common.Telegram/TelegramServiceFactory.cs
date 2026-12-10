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
    public ITelegramSender GetSender(TelegramBotKey? botKey = null)
    {
        EnsureDefaultBot(botKey);
        return new TelegramSender(options, httpClientFactory, loggerFactory.CreateLogger<TelegramSender>());
    }

    public ITelegramBotInfoProvider GetBotInfo(TelegramBotKey? botKey = null)
    {
        EnsureDefaultBot(botKey);
        return new TelegramBotInfoProvider(options, httpClientFactory);
    }

    private void EnsureDefaultBot(TelegramBotKey? botKey)
    {
        if (botKey is not null && botKey != options.Value.BotKey)
        {
            throw new ArgumentException("The requested Telegram bot key does not match the configured default bot.", nameof(botKey));
        }
    }
}
