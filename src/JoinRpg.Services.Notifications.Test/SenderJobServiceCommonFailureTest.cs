using JoinRpg.Common.WebInfrastructure.Job;
using JoinRpg.Data.Write.Interfaces.Notifications;
using JoinRpg.DomainTypes.Notifications;
using JoinRpg.Services.Notifications.Senders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace JoinRpg.Services.Notifications.Test;

public class SenderJobServiceCommonFailureTest
{
    [Fact]
    public async Task CommonFailure_ReturnsMessageToQueue_WithoutConsumingAttempt()
    {
        var repository = new FakeNotificationRepository();
        var messageId = new NotificationId(42);
        var message = new TargetedNotificationMessageForRecipient(
            new NotificationMessageForRecipient(new MarkdownString("body"), new UserIdentification(1), "header", new UserIdentification(2), null, DateTimeOffset.UtcNow),
            NotificationAddress.Ui(),
            Attempts: 3,
            messageId);
        repository.Enqueue(message);

        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddSingleton<INotificationRepository>(repository);
        builder.Services.Configure<NotificationWorkerOptions>(o =>
        {
            // Один сбой сразу переводит джобу в кулдаун, а нулевой MaxCooldownPause сразу его останавливает —
            // так итерация обработки одного сообщения завершается предсказуемо, без реальных задержек.
            o.MaxSubsequentFailures = 1;
            o.MaxCooldownPause = TimeSpan.Zero;
            o.EmptyPause = TimeSpan.FromMilliseconds(10);
        });
        builder.Services.AddSenderJob<CommonFailureSenderJob>().AddContinuousJobs();

        using var host = builder.Build();
        var beforeSending = DateTimeOffset.UtcNow;
        await host.StartAsync();
        await Task.WhenAny(repository.ProcessedSignal.Task, Task.Delay(TimeSpan.FromSeconds(5)));
        await host.StopAsync();

        repository.ProcessedSignal.Task.IsCompletedSuccessfully.ShouldBeTrue();
        repository.MarkSendingFailedCalls.ShouldBeEmpty();
        repository.MarkSendingSucceededCalls.ShouldBeEmpty();
        var call = repository.MarkEnqueuedCalls.ShouldHaveSingleItem();
        call.Id.ShouldBe(messageId);
        call.Channel.ShouldBe(NotificationChannel.ShowInUi);
        call.SendAfter.ShouldBeInRange(beforeSending, DateTimeOffset.UtcNow);
        call.Attempts.ShouldBe(3); // общая ошибка не должна тратить попытку сообщения
    }

    [Fact]
    public async Task CommonFailure_WithRetryAfter_EnqueuesAfterRetryAfterWithoutConsumingAttempt()
    {
        var repository = new FakeNotificationRepository();
        var messageId = new NotificationId(43);
        var message = new TargetedNotificationMessageForRecipient(
            new NotificationMessageForRecipient(new MarkdownString("body"), new UserIdentification(1), "header", new UserIdentification(2), null, DateTimeOffset.UtcNow),
            NotificationAddress.Ui(),
            Attempts: 3,
            messageId);
        repository.Enqueue(message);

        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddSingleton<INotificationRepository>(repository);
        builder.Services.Configure<NotificationWorkerOptions>(o =>
        {
            o.MaxSubsequentFailures = 1;
            o.MaxCooldownPause = TimeSpan.Zero;
            o.EmptyPause = TimeSpan.FromMilliseconds(10);
        });
        builder.Services.AddSenderJob<RateLimitedSenderJob>().AddContinuousJobs();

        using var host = builder.Build();
        var beforeSending = DateTimeOffset.UtcNow;
        await host.StartAsync();
        await Task.WhenAny(repository.ProcessedSignal.Task, Task.Delay(TimeSpan.FromSeconds(5)));
        await host.StopAsync();

        repository.ProcessedSignal.Task.IsCompletedSuccessfully.ShouldBeTrue();
        var call = repository.MarkEnqueuedCalls.ShouldHaveSingleItem();
        call.SendAfter.ShouldBeGreaterThanOrEqualTo(beforeSending + TimeSpan.FromSeconds(17));
        call.Attempts.ShouldBe(3);
    }

    [Theory]
    [InlineData(5, 17, 17)]
    [InlineData(20, 17, 20)]
    [InlineData(20, null, 20)]
    public void ApplyRetryAfter_KeepsMaximumOfExistingAndTelegramDelay(
        int existingDelaySeconds,
        int? retryAfterSeconds,
        int expectedDelaySeconds)
    {
        TimeSpan? retryAfter = retryAfterSeconds is { } seconds ? TimeSpan.FromSeconds(seconds) : null;

        var result = SenderJobService<CommonFailureSenderJob>.ApplyRetryAfter(
            TimeSpan.FromSeconds(existingDelaySeconds),
            retryAfter);

        result.ShouldBe(TimeSpan.FromSeconds(expectedDelaySeconds));
    }

    [Theory]
    [InlineData(0, 10)] // первая неудача: раньше пауза была нулевой и ретрай уходил мгновенно (#4936)
    [InlineData(1, 40)]
    [InlineData(4, 250)]
    public void GetNextAttemptDelay_GrowsFromBasePauseOnFirstRetry(int attempts, int expectedDelaySeconds)
    {
        var result = SenderJobService<CommonFailureSenderJob>.GetNextAttemptDelay(
            TimeSpan.FromSeconds(10),
            attempts,
            hysteresisFactor: 0);

        result.ShouldBe(TimeSpan.FromSeconds(expectedDelaySeconds));
    }

    private sealed class CommonFailureSenderJob : ISenderJob
    {
        public static NotificationChannel Channel => NotificationChannel.ShowInUi;

        public NotificationChannel InstanceChannel => Channel;

        public bool Enabled => true;

        public Task<SendingResult> SendAsync(TargetedNotificationMessageForRecipient message, CancellationToken stoppingToken)
            => Task.FromResult(SendingResult.CommonFailure());
    }

    private sealed class RateLimitedSenderJob : ISenderJob
    {
        public static NotificationChannel Channel => NotificationChannel.ShowInUi;

        public NotificationChannel InstanceChannel => Channel;

        public bool Enabled => true;

        public Task<SendingResult> SendAsync(TargetedNotificationMessageForRecipient message, CancellationToken stoppingToken)
            => Task.FromResult(SendingResult.CommonFailure() with { RetryAfter = TimeSpan.FromSeconds(17) });
    }
}
