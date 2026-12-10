using System.ComponentModel;
using JoinRpg.Common.PrimitiveTypes;

namespace JoinRpg.Common.Telegram;

/// <summary>
/// Ключ, по которому приложение выбирает бота в <see cref="ITelegramServiceFactory"/>. Сравнивается ordinal,
/// с учётом регистра. В конфигурации задаётся строкой.
/// </summary>
/// <remarks>
/// <c>Parse</c>, <c>TryParse</c>, <c>FromOptional</c>, неявное приведение из строки и привязка конфигурации
/// обрезают пробелы по краям и отклоняют пустую строку. Позиционный конструктор значение не проверяет —
/// в коде создавайте ключ через <c>Parse</c> или неявное приведение.
/// </remarks>
// Генератор не добавляет TypeConverter, а без него биндер конфигурации не заполнит TelegramBotOptions.BotKey
[TypeConverter(typeof(TypedEntityIdTypeConverter<TelegramBotKey>))]
[TypedStringValue]
public partial record TelegramBotKey(string Value);
