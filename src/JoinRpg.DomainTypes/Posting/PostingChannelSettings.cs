using System.Text.Json.Serialization;

namespace JoinRpg.DomainTypes.Posting;

/// <summary>
/// Настройки канала публикации. Закрытая иерархия: наследники только в этой сборке,
/// поэтому switch по ней компилятор проверяет на исчерпываемость без default-ветки.
/// Дискриминатор нужен для сериализации по базовому типу (параметры Blazor-островов).
/// </summary>
[JsonPolymorphic]
[JsonDerivedType(typeof(TelegramChannelSettings), "telegram")]
public closed record PostingChannelSettings;

/// <summary>
/// <see cref="TelegramChatId"/> — единый числовой идентификатор адресата в Telegram Bot API: тот
/// же тип, что и для личных чатов, отдельного типа chat id для каналов/групп не нужно.
/// Адресатом может быть канал, группа или супергруппа.
/// <see cref="MessageThreadId"/> — тема форума в супергруппе (<c>message_thread_id</c>); null — без темы.
/// Null не пишется в json, чтобы настройки без темы сохраняли формат бэкфилла миграции.
/// </summary>
public sealed record TelegramChannelSettings(
    TelegramChatId ChatId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] TelegramMessageThreadId? MessageThreadId = null) : PostingChannelSettings
{
    [JsonIgnore]
    public TelegramSendTarget Target => new(ChatId, MessageThreadId);
}
