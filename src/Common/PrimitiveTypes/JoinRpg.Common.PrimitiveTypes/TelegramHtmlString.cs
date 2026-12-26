namespace JoinRpg.Common.PrimitiveTypes;

/// <summary>Готовая HTML-разметка для отправки в Telegram. Тип не экранирует и не проверяет содержимое.</summary>
/// <param name="Contents">HTML-текст сообщения в формате, который понимает Telegram Bot API.</param>
public record class TelegramHtmlString(string Contents);
