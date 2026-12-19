namespace JoinRpg.Common.PrimitiveTypes;

/// <summary>
/// Куда отправить сообщение в Telegram: чат и, для форума в супергруппе, тема.
/// </summary>
/// <param name="ChatId">Чат-получатель: пользователь, группа или канал.</param>
/// <param name="MessageThreadId">Тема форума; <see langword="null"/> — чат без темы (или общая тема форума).</param>
public sealed record TelegramSendTarget(TelegramChatId ChatId, TelegramMessageThreadId? MessageThreadId = null)
{
    /// <summary>Отправка в чат без темы.</summary>
    public static implicit operator TelegramSendTarget(TelegramChatId chatId) => new(chatId);
}
