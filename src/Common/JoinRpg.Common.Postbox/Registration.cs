using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace JoinRpg.Common.Postbox;

/// <summary>Регистрация отправки через Yandex Cloud Postbox в DI.</summary>
public static class Registration
{
    /// <summary>
    /// Регистрирует <see cref="IPostboxSender"/> и настройки <see cref="PostboxOptions"/> из секции <c>Postbox</c>.
    /// </summary>
    /// <remarks>
    /// Если отправка включена, а <c>Endpoint</c>, <c>AccessKey</c> или <c>SecretKey</c> не заданы, хост не запустится.
    /// </remarks>
    /// <param name="services">Коллекция сервисов.</param>
    /// <param name="configuration">Конфигурация, содержащая секцию <c>Postbox</c>.</param>
    /// <returns><paramref name="services"/> для цепочки вызовов.</returns>
    public static IServiceCollection AddJoinRpgPostbox(this IServiceCollection services, IConfiguration configuration)
    {
        _ = services.AddSingleton<IValidateOptions<PostboxOptions>, PostboxOptionsValidator>();
        _ = services.AddOptions<PostboxOptions>()
            .Bind(configuration.GetSection("Postbox"))
            .ValidateOnStart();

        return services
            .AddSingleton<PostboxClientFactory>()
            .AddSingleton<IPostboxSender, PostboxSender>();
    }
}
