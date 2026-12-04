using JoinRpg.Common.PrimitiveTypes;

namespace JoinRpg.Common.Telegram;

/// <summary>
/// Сведения о боте и его чатах: <c>getMe</c>, недавние чаты и права публикации.
/// </summary>
public interface ITelegramBotInfoProvider
{
    Task<TelegramBotInfoResult> GetMeAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Разовый discovery групп, супергрупп и каналов по <c>my_chat_member</c> через <c>getUpdates</c>
    /// без offset: окно около 24 часов и не больше 100 updates, а не полный список чатов.
    /// </summary>
    /// <remarks>
    /// Несовместим с webhook и long polling того же бота: у Telegram одна очередь updates на бота.
    /// При включённом webhook <c>getUpdates</c> вернёт ошибку, а при одновременном long polling Telegram
    /// прерывает один из конкурирующих запросов (409 Conflict) — в том числе основной цикл получения
    /// сообщений. Кроме того, Telegram запоминает переданный <c>allowed_updates=[my_chat_member]</c> как
    /// настройку бота: polling или webhook, не задающие <c>allowed_updates</c> явно, после этого перестанут
    /// получать остальные типы updates. Не вызывайте в приложениях, которые сами принимают updates.
    /// </remarks>
    Task<TelegramRecentChatsResult> GetRecentChatsAsync(
        CancellationToken cancellationToken = default);

    Task<TelegramChatAccessResult> CheckAccessAsync(
        TelegramChatId chatId,
        CancellationToken cancellationToken = default);
}
