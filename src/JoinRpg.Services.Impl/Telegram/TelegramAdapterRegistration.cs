using JoinRpg.Services.Interfaces.Notification;
using Microsoft.Extensions.DependencyInjection;

namespace JoinRpg.Services.Impl.Telegram;

public static class TelegramAdapterRegistration
{
    public static IServiceCollection AddJoinRpgTelegramAdapters(this IServiceCollection services)
    {
        _ = services.AddTransient<ITelegramNotificationServiceFactory, TelegramNotificationServiceFactoryAdapter>();
        _ = services.AddTransient<ITelegramNotificationService>(serviceProvider
            => serviceProvider.GetRequiredService<ITelegramNotificationServiceFactory>().GetService(null));
        _ = services.AddTransient<ITelegramBotChatsService, TelegramBotChatsServiceAdapter>();
        return services;
    }
}
