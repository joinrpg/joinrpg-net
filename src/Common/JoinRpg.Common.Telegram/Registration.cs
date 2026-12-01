using JoinRpg.Services.Interfaces.Notification;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Telegram.Bot;

namespace JoinRpg.Common.Telegram;

public static class Registration
{
    public static IServiceCollection AddJoinRpgTelegram(this IServiceCollection services, IConfiguration configuration)
    {
        _ = services.AddOptions<TelegramBotOptions>()
            .Bind(configuration.GetSection("Telegram"))
            .Validate(
                options => TelegramBotOptions.Validate(options) is null,
                "Telegram:BotId and Telegram:BotSecret must be configured together when Telegram:Enabled is not false.")
            .ValidateOnStart();

        _ = services.AddHttpClient(TelegramHttpClientFactory.HttpClientName)
            .RemoveAllLoggers()
            .ConfigurePrimaryHttpMessageHandler(serviceProvider => TelegramHttpClientFactory.CreateHandler(
                serviceProvider.GetRequiredService<IOptions<TelegramBotOptions>>().Value.Proxy,
                serviceProvider.GetRequiredService<ILogger<TelegramServiceFactory>>()));

        _ = services.AddTransient<ITelegramSender, TelegramSender>();
        _ = services.AddTransient<ITelegramBotInfoProvider, TelegramBotInfoProvider>();
        _ = services.AddTransient<ITelegramChatService, TelegramChatService>();
        _ = services.AddTransient<ITelegramServiceFactory, TelegramServiceFactory>();
        _ = services.AddSingleton<ITelegramHtmlPreparer, TelegramHtmlPreparer>();

        return services;
    }

    public static IServiceCollection AddJoinTelegram(this IServiceCollection services)
    {
        _ = services
            .AddTransient<TelegramLoginValidator>()
            .AddTransient<TelegramNotificationServiceImpl>()
            .AddTransient<StubTelegramNotificationService>()
            .AddTransient<ITelegramNotificationService>(services =>
            {
                var options = services.GetRequiredService<IOptions<TelegramLoginOptions>>();
                if (!options.Value.Enabled)
                {
                    return services.GetRequiredService<StubTelegramNotificationService>();
                }
                return services.GetRequiredService<TelegramNotificationServiceImpl>();
            })
            .AddTransient<ITelegramNotificationServiceFactory, DefaultOnlyTelegramNotificationServiceFactory>()
            .AddTransient<TelegramBotChatsService>()
            .AddTransient<StubTelegramBotChatsService>()
            .AddTransient<JoinRpg.Services.Interfaces.Notification.ITelegramBotChatsService>(services =>
            {
                var options = services.GetRequiredService<IOptions<TelegramLoginOptions>>();
                if (!options.Value.Enabled)
                {
                    return services.GetRequiredService<StubTelegramBotChatsService>();
                }
                return services.GetRequiredService<TelegramBotChatsService>();
            })
            .AddSingleton(services =>
            {
                var options = services.GetRequiredService<IOptions<TelegramLoginOptions>>().Value;
                var httpClient = TelegramHttpClientFactory.Create(options.Proxy);
                return new TelegramBotClient($"{options.BotId}:{options.BotSecret}", httpClient);
            });


        return services;
    }
}
