using JoinRpg.Services.Interfaces.Notification;
using JoinRpg.Services.Interfaces.Posting;

namespace JoinRpg.Common.Telegram;

/// <summary>
/// Контроль доступа бота к Telegram-каналу публикации. HTTP к Telegram не делает сам,
/// делегирует в <see cref="ITelegramBotChatsService"/> — так TelegramBotClient остаётся
/// internal в этой сборке.
/// </summary>
public class TelegramChannelControlService(TelegramChatId chatId, ITelegramBotChatsService botChatsService) : IChannelControlService
{
    public Task<ChannelAccess> CheckAccess(CancellationToken cancellationToken)
        => botChatsService.CheckChannelAccess(chatId, cancellationToken);
}
