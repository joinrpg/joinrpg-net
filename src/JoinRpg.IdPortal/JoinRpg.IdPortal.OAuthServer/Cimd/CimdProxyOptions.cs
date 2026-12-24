using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Configuration;

namespace JoinRpg.IdPortal.OAuthServer.Cimd;

/// <summary>
/// Прокси — запасной путь к CIMD-документу, когда напрямую он недоступен. Секция
/// <c>OutboundProxy</c>, а если она не настроена — <c>Telegram:Proxy</c>.
/// </summary>
public class CimdProxyOptions
{
    /// <summary>Адрес вида http://host:8080 или socks5://host:1080; пусто — прокси нет.</summary>
    public string? Address { get; set; }

    /// <summary>Имя пользователя; если не задано, авторизация не используется.</summary>
    public string? Username { get; set; }

    /// <summary>Пароль; учитывается только вместе с <see cref="Username"/>.</summary>
    public string? Password { get; set; }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Address);

    /// <summary>
    /// Секция берётся целиком, без слияния полей: иначе к новому адресу подставились бы старые
    /// логин и пароль. То же правило — в <c>AddJoinRpgTelegram</c>.
    /// </summary>
    internal static IConfigurationSection SelectSection(IConfiguration configuration)
    {
        var outboundProxy = configuration.GetSection("OutboundProxy");
        return string.IsNullOrWhiteSpace(outboundProxy[nameof(Address)])
            ? configuration.GetSection("Telegram:Proxy")
            : outboundProxy;
    }

    /// <summary>
    /// Адрес прокси только из схемы, хоста и порта — его безопасно писать в лог, даже если
    /// в настройку по ошибке вписали логин и пароль.
    /// </summary>
    internal bool TryGetUri([NotNullWhen(true)] out Uri? uri)
    {
        uri = null;
        if (!Uri.TryCreate(Address, UriKind.Absolute, out var parsed)
            || parsed.Scheme is not ("http" or "https" or "socks4" or "socks4a" or "socks5")
            || string.IsNullOrEmpty(parsed.Host)
            // У socks-схем нет порта по умолчанию: без него Port == -1, и HttpClient упал бы
            // с ArgumentOutOfRangeException уже во время запроса.
            || parsed.Port <= 0)
        {
            return false;
        }

        uri = new UriBuilder(parsed.Scheme, parsed.Host, parsed.Port).Uri;
        return true;
    }
}
