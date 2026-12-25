using JoinRpg.Common.WebInfrastructure.Job;
using JoinRpg.Services.Notifications.Senders;
using JoinRpg.Services.Notifications.Senders.PostboxEmail;
using Microsoft.Extensions.DependencyInjection;

namespace JoinRpg.Services.Notifications;

public static class NotificationRegistration
{
    public static IServiceCollection AddJoinNotificationLayerServices(this IServiceCollection services)
    {
        return services
            .AddTransient<INotificationService, NotificationServiceImpl>()
            ;
    }

    /// <summary>
    /// Джобы отправки уведомлений. Транспорты регистрирует приложение: <c>AddJoinRpgPostbox</c> и <c>AddJoinRpgTelegram</c>.
    /// </summary>
    public static IServiceCollection AddJoinNotificationJobs(this IServiceCollection services)
    {
        return services
            .AddSenderJob<UiSenderJobService>()
            .AddSenderJob<PostboxSenderJobService>()
            .AddSenderJob<TelegramSenderJobService>()
            .AddContinuousJob<NotificationQueueMetricsPublisher>()
            ;
    }

    internal static IServiceCollection AddSenderJob<TSenderJob>(this IServiceCollection serviceCollection)
        where TSenderJob : class, ISenderJob
    {
        return serviceCollection
            .AddScoped<TSenderJob>()
            .AddScoped<ISenderJob>(sp => sp.GetRequiredService<TSenderJob>())
            .AddContinuousJob<SenderJobService<TSenderJob>>();
    }
}
