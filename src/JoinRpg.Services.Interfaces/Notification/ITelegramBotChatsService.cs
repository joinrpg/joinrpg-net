using JoinRpg.Services.Interfaces.Posting;

namespace JoinRpg.Services.Interfaces.Notification;

/// <summary>
/// Список чатов и каналов, в которых состоит бот. Источник — входящие апдейты
/// <c>my_chat_member</c>, которые Telegram хранит около 24 часов, поэтому видны только
/// недавно добавленные чаты (ADR010, создание канала рекламы из админки).
/// </summary>
public interface ITelegramBotChatsService
{
    Task<TelegramBotChatsResult> GetBotChats(CancellationToken cancellationToken);

    /// <summary>
    /// Проверяет, может ли бот постить в чат: getChat (тип чата) + getChatMember
    /// (статус бота и can_post_messages). В отличие от <see cref="GetBotChats"/> не зависит
    /// от 24-часового окна апдейтов.
    /// </summary>
    Task<ChannelAccess> CheckChannelAccess(TelegramChatId chatId, CancellationToken cancellationToken);
}

public record TelegramBotChatsResult(bool Enabled, string? BotName, IReadOnlyCollection<TelegramBotChat> Chats)
{
    public static TelegramBotChatsResult Disabled { get; } = new(false, null, []);
}

public record TelegramBotChat(TelegramChatId ChatId, string Title);
