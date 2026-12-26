namespace JoinRpg.Common.WebInfrastructure.Auth;

/// <summary>
/// Настройки OIDC-клиента для логина через id.joinrpg.ru. Читаются из секции конфигурации <c>JoinRpgOidc</c>.
/// </summary>
public class JoinRpgOidcOptions
{
    /// <summary>
    /// Адрес издателя OIDC (по умолчанию id.joinrpg.ru).
    /// </summary>
    public Uri Issuer { get; set; } = new("https://id.joinrpg.ru/");

    /// <summary>
    /// Идентификатор клиента в id.joinrpg.ru.
    /// </summary>
    public required string ClientId { get; set; }

    /// <summary>
    /// Секрет клиента, передаётся в регистрацию OpenIddict. Может быть не задан.
    /// </summary>
    public string? ClientSecret { get; set; }
}
