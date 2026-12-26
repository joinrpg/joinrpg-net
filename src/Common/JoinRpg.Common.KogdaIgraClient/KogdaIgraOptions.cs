namespace JoinRpg.Common.KogdaIgraClient;

/// <summary>
/// Настройки клиента КогдаИгры.
/// </summary>
public class KogdaIgraOptions
{
    /// <summary>
    /// Базовый адрес API КогдаИгры, например <c>https://kogda-igra.ru</c>.
    /// Обязателен: без него любой вызов клиента завершается <see cref="KogdaIgraConnectException"/>.
    /// </summary>
    public Uri HostName { get; set; } = null!;
}
