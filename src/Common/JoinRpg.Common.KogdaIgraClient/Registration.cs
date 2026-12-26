using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace JoinRpg.Common.KogdaIgraClient;

/// <summary>
/// Регистрация клиента КогдаИгры в DI.
/// </summary>
public static class Registration
{
    /// <summary>
    /// Регистрирует <see cref="KogdaIgraOptions"/> и типизированный <see cref="HttpClient"/> для <see cref="IKogdaIgraApiClient"/>.
    /// Базовый адрес клиента берётся из <see cref="KogdaIgraOptions.HostName"/>, поэтому опции нужно настроить отдельно.
    /// </summary>
    /// <param name="services">Коллекция сервисов.</param>
    public static void AddKogdaIgraClient(this IServiceCollection services)
    {
        _ = services.AddOptions<KogdaIgraOptions>();
        _ = services.AddHttpClient<IKogdaIgraApiClient, KogdaIgraApiClient>(
            (s, c) => c.BaseAddress = s.GetRequiredService<IOptions<KogdaIgraOptions>>().Value.HostName);
    }
}
