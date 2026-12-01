using Microsoft.Extensions.Options;

namespace JoinRpg.Common.Telegram;

internal sealed class TelegramServiceFactory(
    IOptions<TelegramBotOptions> options,
    ITelegramSender defaultSender,
    ITelegramBotInfoProvider defaultBotInfoProvider,
    ITelegramChatService defaultChats) : ITelegramServiceFactory
{
    public ITelegramSender GetSender(string? botKey = null) => GetDefaultService(botKey, defaultSender);

    public ITelegramBotInfoProvider GetBotInfo(string? botKey = null) => GetDefaultService(botKey, defaultBotInfoProvider);

    public ITelegramChatService GetChats(string? botKey = null) => GetDefaultService(botKey, defaultChats);

    private T GetDefaultService<T>(string? botKey, T defaultService)
    {
        if (!string.IsNullOrEmpty(botKey)
            && !string.Equals(botKey, options.Value.BotKey, StringComparison.Ordinal))
        {
            throw new ArgumentException("The requested Telegram bot key does not match the configured default bot.", nameof(botKey));
        }

        return defaultService;
    }
}
