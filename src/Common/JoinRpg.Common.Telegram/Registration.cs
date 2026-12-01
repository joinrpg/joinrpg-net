using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JoinRpg.Common.Telegram;

public static class Registration
{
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

        _ = services.AddTransient<ITelegramSender, TelegramSender>();
        _ = services.AddTransient<ITelegramBotInfoProvider, TelegramBotInfoProvider>();
        _ = services.AddTransient<ITelegramChatService, TelegramChatService>();
        _ = services.AddTransient<ITelegramServiceFactory, TelegramServiceFactory>();
        _ = services.AddSingleton<ITelegramHtmlPreparer, TelegramHtmlPreparer>();

        return services;
    }
}
