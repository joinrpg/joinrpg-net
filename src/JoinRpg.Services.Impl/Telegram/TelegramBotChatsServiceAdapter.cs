using JoinRpg.Common.Telegram;
using JoinRpg.Services.Interfaces.Notification;
using Microsoft.Extensions.Options;
using LegacyTelegramBotChat = JoinRpg.Services.Interfaces.Notification.TelegramBotChat;

namespace JoinRpg.Services.Impl.Telegram;

[Obsolete("Use JoinRpg.Common.Telegram.ITelegramBotInfoProvider; adapter will be removed next iteration")]
internal sealed class TelegramBotChatsServiceAdapter(
    ITelegramServiceFactory telegramServiceFactory,
    IOptions<TelegramLoginOptions> options) : ITelegramBotChatsService
{
    public async Task<TelegramBotChatsResult> GetBotChats(CancellationToken cancellationToken)
    {
        var result = await telegramServiceFactory.GetBotInfo().GetRecentChatsAsync(cancellationToken);
        return result switch
        {
            TelegramRecentChatsSucceeded succeeded => new TelegramBotChatsResult(
                true,
                options.Value.BotName,
                [.. succeeded.Chats.Select(chat => new LegacyTelegramBotChat(chat.ChatId, chat.Title))]),
            TelegramRecentChatsDisabled => TelegramBotChatsResult.Disabled,
            TelegramRecentChatsFailed failed => throw new InvalidOperationException(
                $"Telegram chat discovery failed: {failed.Error.Description ?? failed.Error.Kind.ToString()}"),
            _ => throw new ArgumentOutOfRangeException(nameof(result)),
        };
    }
}
