using JoinRpg.Common.PrimitiveTypes;

namespace JoinRpg.Common.Telegram;

/// <summary>
/// Настройки бота из секции конфигурации <c>Telegram</c>. Токен Bot API собирается
/// как <c>{BotId}:{BotSecret}</c>.
/// </summary>
/// <remarks>
/// <c>BotId</c> и <c>BotSecret</c> задаются вместе. При <c>Enabled=true</c> они обязательны, при
/// <c>Enabled=false</c> не проверяются. В приложении с хостом нарушение этих правил останавливает запуск;
/// <see cref="Proxy"/> при запуске не проверяется.
/// </remarks>
public class TelegramBotOptions
{
    /// <summary>
    /// Идентификатор бота — часть токена до двоеточия. Бот в Telegram — пользователь, поэтому это обычный
    /// <see cref="TelegramChatId"/>. В конфигурации задаётся числом.
    /// </summary>
    public TelegramChatId? BotId { get; set; }

    /// <summary>Секретная часть токена бота — после двоеточия.</summary>
    public string? BotSecret { get; set; }

    /// <summary>
    /// Ключ, по которому бот выбирается в <see cref="ITelegramServiceFactory"/>. Если не задан, к боту
    /// можно обратиться только с пустым ключом.
    /// </summary>
    public TelegramBotKey? BotKey { get; set; }

    /// <summary>
    /// Явное включение или выключение бота. Если не задано, бот включён, когда заданы и
    /// <see cref="BotId"/>, и <see cref="BotSecret"/>.
    /// </summary>
    public bool? Enabled { get; set; }

    /// <summary>
    /// Proxy для запросов к Bot API; <see langword="null"/> — без явного proxy, действуют системные
    /// настройки (в том числе переменные <c>HTTPS_PROXY</c>/<c>ALL_PROXY</c>).
    /// </summary>
    public TelegramProxyOptions? Proxy { get; set; }

    /// <summary>
    /// Итоговое состояние бота с учётом <see cref="Enabled"/>. Выключенный бот не ходит в сеть, а сервисы
    /// возвращают результаты <c>Disabled</c>.
    /// </summary>
    public bool IsEnabled => Enabled ?? (BotId is not null && !string.IsNullOrWhiteSpace(BotSecret));
}
