using JoinRpg.Data.Write.Interfaces.Notifications;
using JoinRpg.DomainTypes.Notifications;
using JoinRpg.Services.Notifications.Senders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace JoinRpg.Services.Notifications.Test;

public class SenderJobServiceEnabledCheckFailureTest
{
    // Fail-closed: ошибка при проверке Enabled — штатное завершение джобы без отправки, а не падение.
    [Fact]
    public async Task EnabledCheckFailure_CompletesWithoutSending()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddSingleton<INotificationRepository>(new FakeNotificationRepository());
        builder.Services.AddSenderJob<ThrowingEnabledSenderJob>();

        using var host = builder.Build();

        var job = host.Services.GetRequiredService<SenderJobService<ThrowingEnabledSenderJob>>();
        await job.ExecuteAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5));
    }

    private sealed class ThrowingEnabledSenderJob : ISenderJob
    {
        public static NotificationChannel Channel => NotificationChannel.ShowInUi;

        public NotificationChannel InstanceChannel => Channel;

        public bool Enabled => throw new InvalidOperationException("Не удалось прочитать конфигурацию отправителя");

        public Task<SendingResult> SendAsync(TargetedNotificationMessageForRecipient message, CancellationToken stoppingToken)
            => throw new InvalidOperationException("Отправитель не должен вызываться");
    }
}
