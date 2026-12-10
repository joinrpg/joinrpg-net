using JoinRpg.Data.Write.Interfaces.Notifications;
using JoinRpg.DomainTypes.Notifications;
using JoinRpg.Services.Notifications.Senders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace JoinRpg.Services.Notifications.Test;

public class SenderJobServiceTimeoutTest
{
    // Таймаут HTTP-клиента отправителя — это TaskCanceledException без остановки хоста.
    // Он должен считаться повторяемой ошибкой сообщения, а не остановкой джобы: иначе канал замолчит до рестарта пода.
    [Fact]
    public async Task SenderTimeout_RetriesMessage_AndKeepsRunning()
    {
        var repository = new FakeNotificationRepository();
        var messageId = new NotificationId(42);
        repository.Enqueue(new TargetedNotificationMessageForRecipient(
            new NotificationMessageForRecipient(new MarkdownString("body"), new UserIdentification(1), "header", new UserIdentification(2), null, DateTimeOffset.UtcNow),
            NotificationAddress.Ui(),
            Attempts: 0,
            messageId));

        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddSingleton<INotificationRepository>(repository);
        builder.Services.Configure<NotificationWorkerOptions>(o => o.EmptyPause = TimeSpan.FromMilliseconds(10));
        builder.Services.AddSenderJob<TimeoutSenderJob>();

        using var host = builder.Build();
        using var cts = new CancellationTokenSource();
        var job = host.Services.GetRequiredService<SenderJobService<TimeoutSenderJob>>();

        var run = job.ExecuteAsync(cts.Token);
        await repository.ProcessedSignal.Task.WaitAsync(TimeSpan.FromSeconds(5));

        // Даём джобе прокрутить несколько холостых итераций: выход из цикла после ретрая должен быть пойман здесь,
        // ведь штатное завершение после отмены ниже тест принимает.
        await Task.Delay(TimeSpan.FromMilliseconds(100));
        run.IsCompleted.ShouldBeFalse(); // джоба продолжает крутиться
        repository.MarkEnqueuedCalls.ShouldHaveSingleItem().Id.ShouldBe(messageId);

        await cts.CancelAsync();
        // Остановка хоста завершает джобу, но как — зависит от момента отмены: внутри Task.Delay вылетит
        // OperationCanceledException, а между итерациями цикл выйдет штатно по проверке токена. Годятся оба исхода.
        try
        {
            await run.WaitAsync(TimeSpan.FromSeconds(5));
        }
        catch (OperationCanceledException)
        {
        }
    }

    private sealed class TimeoutSenderJob : ISenderJob
    {
        public static NotificationChannel Channel => NotificationChannel.ShowInUi;

        public NotificationChannel InstanceChannel => Channel;

        public bool Enabled => true;

        public Task<SendingResult> SendAsync(TargetedNotificationMessageForRecipient message, CancellationToken stoppingToken)
            => throw new TaskCanceledException("The request was canceled due to the configured HttpClient.Timeout");
    }
}
