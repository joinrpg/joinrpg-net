namespace JoinRpg.Portal.Infrastructure.Authentication;

/// <summary>
/// Клиент Portal в IdPortal для входа и выхода через него (#6380), секция <c>JoinRpgOidc</c>.
/// Клиента заводят в админке IdPortal, адрес самого IdPortal берётся из <c>JoinRpgHostNames:IdHost</c>.
/// </summary>
public class IdPortalLoginOptions
{
    public const string SectionName = "JoinRpgOidc";

    /// <summary>Не задан — вход через IdPortal выключен, работает форма Portal.</summary>
    public string? ClientId { get; set; }

    public string? ClientSecret { get; set; }

    /// <summary>Сколько запрос ждёт метаданные IdPortal, пока их нет в кеше. Потом считаем, что IdPortal недоступен.</summary>
    public TimeSpan MetadataTimeout { get; set; } = TimeSpan.FromSeconds(5);

    public bool IsEnabled => !string.IsNullOrWhiteSpace(ClientId);
}
