using JoinRpg.Services.Interfaces.Notification;
using Microsoft.Extensions.DependencyInjection;

namespace JoinRpg.Services.Impl.Telegram;

public static class TelegramAdapterRegistration
{
    public static IServiceCollection AddJoinRpgTelegramAdapters(this IServiceCollection services)
    {
#pragma warning disable CS0618 // Временные адаптеры регистрируются до их удаления в следующей итерации
        _ = services.AddTransient<ITelegramNotificationServiceFactory, TelegramNotificationServiceFactoryAdapter>();
        _ = services.AddTransient<ITelegramNotificationService>(serviceProvider
            => serviceProvider.GetRequiredService<ITelegramNotificationServiceFactory>().GetService(null));
        _ = services.AddTransient<ITelegramBotChatsService, TelegramBotChatsServiceAdapter>();
#pragma warning restore CS0618
        return services;
    }
}
