using JoinRpg.Services.Interfaces.Notification;
using JoinRpg.Services.Interfaces.Posting;
using Microsoft.Extensions.Options;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using LegacyTelegramBotChat = JoinRpg.Services.Interfaces.Notification.TelegramBotChat;

namespace JoinRpg.Common.Telegram;

internal class TelegramBotChatsService(TelegramBotClient client, IOptions<TelegramLoginOptions> options) : ITelegramBotChatsService
{
    public async Task<TelegramBotChatsResult> GetBotChats(CancellationToken cancellationToken)
    {
        // Апдейты сознательно не подтверждаются (offset не передаём): очередь этого бота могут
        // читать и внешние потребители вне репозитория. Появление webhook или другого читателя
        // апдейтов сломает этот код. Фильтр allowed_updates серверный — лимит Telegram в 100
        // апдейтов на вызов после фильтра касается только событий my_chat_member.
        var updates = await client.GetUpdates(allowedUpdates: [UpdateType.MyChatMember], cancellationToken: cancellationToken);

        // Апдейты идут от старых к новым — последний статус на чат побеждает
        var lastStatusByChat = new Dictionary<long, (Chat Chat, ChatMemberStatus Status)>();
        foreach (var update in updates)
        {
            // my_chat_member из личного чата (пользователь заблокировал бота) — не наш случай
            if (update.MyChatMember is not { } memberUpdate
                || memberUpdate.Chat.Type is not (ChatType.Channel or ChatType.Group or ChatType.Supergroup))
            {
                continue;
            }
            lastStatusByChat[memberUpdate.Chat.Id] = (memberUpdate.Chat, memberUpdate.NewChatMember.Status);
        }

        var chats = lastStatusByChat.Values
            .Where(x => x.Status is ChatMemberStatus.Member or ChatMemberStatus.Administrator)
            .Select(x => new LegacyTelegramBotChat(new TelegramChatId(x.Chat.Id), GetTitle(x.Chat)))
            .ToList();
        return new TelegramBotChatsResult(true, options.Value.BotName, chats);
    }

    private static string GetTitle(Chat chat) => chat.Title ?? chat.Username ?? chat.Id.ToString();

    public async Task<ChannelAccess> CheckChannelAccess(TelegramChatId chatId, CancellationToken cancellationToken)
    {
        if (options.Value.BotId is not { } botId)
        {
            return ChannelAccess.Unknown("Telegram-бот не настроен");
        }

        try
        {
            // getChat нужен ради типа чата: can_post_messages существует только у каналов,
            // у админа группы это поле в ответе отсутствует и десериализуется как false —
            // без типа чата группа давала бы ложное «нет права постинга»
            var chat = await client.GetChat(new ChatId(chatId.Value), cancellationToken);
            var member = await client.GetChatMember(new ChatId(chatId.Value), botId, cancellationToken);
            return MapAccess(chat, member);
        }
        catch (ApiRequestException exception) when (exception.ErrorCode is 400 or 403)
        {
            // 400 «chat not found» / «bot is not a member», 403 «бот выгнан» — доступа нет
            return new ChannelAccess(ChannelAccessStatus.NotMember, exception.Message);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return ChannelAccess.Unknown(exception.Message);
        }
    }

    private static ChannelAccess MapAccess(Chat chat, ChatMember member) => member switch
    {
        ChatMemberLeft or ChatMemberBanned => new ChannelAccess(ChannelAccessStatus.NotMember, null),
        ChatMemberAdministrator admin =>
            chat.Type == ChatType.Channel && !admin.CanPostMessages
                ? new ChannelAccess(ChannelAccessStatus.NoPostingRights, null)
                : ChannelAccess.HasAccess,
        ChatMemberRestricted restricted =>
            restricted.CanSendMessages
                ? ChannelAccess.HasAccess
                : new ChannelAccess(ChannelAccessStatus.NoPostingRights, null),
        _ => ChannelAccess.HasAccess,
    };
}

internal class StubTelegramBotChatsService : ITelegramBotChatsService
{
    public Task<TelegramBotChatsResult> GetBotChats(CancellationToken cancellationToken) => Task.FromResult(TelegramBotChatsResult.Disabled);

    public Task<ChannelAccess> CheckChannelAccess(TelegramChatId chatId, CancellationToken cancellationToken)
        => Task.FromResult(ChannelAccess.Unknown("Telegram-бот не настроен"));
}
