using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace JoinRpg.Common.Telegram;

internal sealed class TelegramServiceFactory(
    IOptions<TelegramBotOptions> options,
    IServiceProvider serviceProvider) : ITelegramServiceFactory
{
    public ITelegramSender GetSender(string? botKey = null) => GetDefaultService<ITelegramSender>(botKey);

    public ITelegramBotInfoProvider GetBotInfo(string? botKey = null) => GetDefaultService<ITelegramBotInfoProvider>(botKey);

    public ITelegramChatService GetChats(string? botKey = null) => GetDefaultService<ITelegramChatService>(botKey);

    private T GetDefaultService<T>(string? botKey)
        where T : notnull
    {
        if (!string.IsNullOrEmpty(botKey)
            && !string.Equals(botKey, options.Value.BotKey, StringComparison.Ordinal))
        {
            throw new ArgumentException("The requested Telegram bot key does not match the configured default bot.", nameof(botKey));
        }

        return serviceProvider.GetRequiredService<T>();
    }
}
