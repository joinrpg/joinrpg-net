using JoinRpg.Common.PrimitiveTypes;

namespace JoinRpg.Common.Telegram;

public interface ITelegramChatService
{
    Task<TelegramRecentChatsResult> GetRecentChatsAsync(
        CancellationToken cancellationToken = default);

    Task<TelegramChatAccessResult> CheckAccessAsync(
        TelegramChatId chatId,
        CancellationToken cancellationToken = default);
}
