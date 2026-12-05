using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JoinRpg.Common.Telegram;

/// <summary>Регистрация Telegram-транспорта в DI.</summary>
public static class Registration
{
    /// <summary>
    /// Регистрирует <see cref="ITelegramServiceFactory"/>, <see cref="ITelegramHtmlPreparer"/>, настройки
    /// <see cref="TelegramBotOptions"/> из секции <c>Telegram</c> и именованный HTTP-клиент с proxy из
    /// <see cref="TelegramBotOptions.Proxy"/>.
    /// </summary>
    /// <remarks>
    /// <see cref="ITelegramSender"/> и <see cref="ITelegramBotInfoProvider"/> отдельно не регистрируются —
    /// их получают через фабрику. Сочетание <c>BotId</c>/<c>BotSecret</c>/<c>Enabled</c> проверяется при
    /// запуске хоста; адрес proxy — нет.
    /// </remarks>
    /// <param name="services">Коллекция сервисов.</param>
    /// <param name="configuration">Конфигурация, содержащая секцию <c>Telegram</c>.</param>
    /// <returns><paramref name="services"/> для цепочки вызовов.</returns>
    public static IServiceCollection AddJoinRpgTelegram(this IServiceCollection services, IConfiguration configuration)
    {
        _ = services.AddOptions<TelegramBotOptions>()
            .Bind(configuration.GetSection("Telegram"))
            .Validate(
                options => TelegramBotOptionsValidator.Validate(options) is null,
                "Telegram:BotId and Telegram:BotSecret must be configured together when Telegram:Enabled is not false.")
            .ValidateOnStart();

        _ = services.AddHttpClient(TelegramHttpClientFactory.HttpClientName)
            .RemoveAllLoggers()
            .ConfigurePrimaryHttpMessageHandler(serviceProvider => TelegramHttpClientFactory.CreateHandler(
                serviceProvider.GetRequiredService<IOptions<TelegramBotOptions>>().Value.Proxy,
                serviceProvider.GetRequiredService<ILogger<TelegramServiceFactory>>()));

        _ = services.AddTransient<ITelegramServiceFactory, TelegramServiceFactory>();
        _ = services.AddSingleton<ITelegramHtmlPreparer, TelegramHtmlPreparer>();

        return services;
    }
}
