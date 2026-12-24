namespace JoinRpg.Common.Telegram;

/// <summary>
/// Proxy для запросов к Bot API — секция <c>OutboundProxy</c>, а если она не настроена —
/// <c>Telegram:Proxy</c>.
/// </summary>
public class TelegramProxyOptions
{
    /// <summary>
    /// Адрес proxy в виде URI, например http://host:8080 или socks5://host:1080
    /// </summary>
    /// <remarks>
    /// Не проверяется при запуске: некорректный адрес даст исключение при первом получении сервиса из фабрики.
    /// </remarks>
    public required string Address { get; set; }

    /// <summary>Имя пользователя proxy; если не задано, авторизация не используется.</summary>
    public string? Username { get; set; }

    /// <summary>Пароль proxy; учитывается только вместе с <see cref="Username"/>.</summary>
    public string? Password { get; set; }
}
