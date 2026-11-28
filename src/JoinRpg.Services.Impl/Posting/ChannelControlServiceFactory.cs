using JoinRpg.Common.Telegram;
using JoinRpg.DomainTypes.Posting;
using JoinRpg.Services.Interfaces.Notification;
using JoinRpg.Services.Interfaces.Posting;

namespace JoinRpg.Services.Impl.Posting;

/// <summary>
/// Знает, какой <see cref="IChannelControlService"/> создать для каждого вида канала
/// публикации. Иерархия <see cref="PostingChannelSettings"/> закрытая, поэтому switch
/// исчерпывающий и проверяется компилятором.
/// </summary>
public class ChannelControlServiceFactory(ITelegramBotChatsService telegramBotChatsService) : IChannelControlServiceFactory
{
    public IChannelControlService? Create(PostingChannelSettings settings) => settings switch
    {
        // chatId = 0 — некорректные настройки, проверять доступ некуда
        TelegramChannelSettings { ChatId.Id: 0 } => null,
        TelegramChannelSettings telegram => new TelegramChannelControlService(telegram.ChatId, telegramBotChatsService),
    };
}
