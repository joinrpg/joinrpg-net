using System.Diagnostics;
using System.Diagnostics.Metrics;
using JoinRpg.Common.WebInfrastructure.Job;
using JoinRpg.Data.Write.Interfaces.Notifications;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JoinRpg.Services.Notifications.Senders;

internal class SenderJobService<TSender>(IServiceProvider serviceProvider,
    ILogger<TSender> logger, // Чтобы логи писались с тем же контекстом, что и изнутри джобы
    IOptions<NotificationWorkerOptions> workerOptions
    ) : IContinuousJob
        where TSender : class, ISenderJob
{
    private static readonly string JobName = typeof(TSender).FullName!;

    private readonly NotificationWorkerOptions WorkerOptions = workerOptions.Value;
    private static readonly Meter meter = new("JoinRpg");
    private static readonly Counter<int> numberOfIndividualFailuresCounter = meter.CreateCounter<int>(JobName.ToLowerInvariant() + "." + "indvidual_failures");
    private static readonly Counter<int> mumberOfIndividualTerminalFailuresCounter = meter.CreateCounter<int>(JobName.ToLowerInvariant() + "." + "indvidual_terminal_failures");
    private static readonly Counter<int> numberOfCommonFailuresCounter = meter.CreateCounter<int>(JobName.ToLowerInvariant() + "." + "common_failures");
    private static readonly Counter<int> numberOfSuccessCounter = meter.CreateCounter<int>(JobName.ToLowerInvariant() + "." + "success");

    /// <summary>
    /// Момент завершения последней итерации (успешной или с ошибкой). Если джоба зависла внутри итерации
    /// (например, застряла в бесконечном ожидании), это значение перестаёт обновляться,
    /// и метрика ниже начинает бесконечно расти.
    /// </summary>
    private static DateTimeOffset lastIterationFinishedAt = DateTimeOffset.UtcNow;

    // Возврат CreateObservableGauge не сохраняем: инструмент живёт, пока жив meter, регистрация не требует хранения ссылки.
    static SenderJobService()
        => _ = meter.CreateObservableGauge(
            JobName.ToLowerInvariant() + "." + "seconds_since_last_iteration",
            () => (DateTimeOffset.UtcNow - lastIterationFinishedAt).TotalSeconds,
            unit: "s",
            description: "Seconds since the sender job last finished an iteration. Growing indefinitely indicates the job is stuck.");

    /// <summary>
    /// Counts the subsequent cooldowns.
    /// </summary>
    private int CooldownCounter { get; set; }

    private int FailureCounter { get; set; }

    /// <summary>
    /// Counts the subsequent successes.
    /// </summary>
    private int SuccessCounter { get; set; }

    /// <summary>
    /// Identifies is queue empty.
    /// </summary>
    private bool QueueIsEmpty { get; set; }

    private TimeSpan? RetryAfter { get; set; }

    // Вызываем статическое свойство интерфейса. Волшебство! Но в процессе JIT компиляции превратится в константу.
    private static NotificationChannel GetChannel<TInnerSender>() where TInnerSender : ISenderJob => TInnerSender.Channel;

    public async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        bool isEnabled;
        try
        {
            isEnabled = IsSenderEnabled();
        }
        catch (Exception ex)
        {
            // Fail-closed: если состояние отправителя неизвестно, джобу не запускаем.
            logger.LogCritical(ex, "Не удалось проверить, включена ли отправка SenderJobService<{senderJobName}>; джоба не запускается", JobName);
            return;
        }

        if (!isEnabled)
        {
            logger.LogInformation("Отправка SenderJobService<{senderJobName}> отключена, джоба не запускается", JobName);
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            using var activity = SenderServiceActivityHolder.ActivitySource.StartActivity($"Iteration of {JobName}");
            activity?.AddTag("jobName", JobName);

            logger.LogDebug("Запущена итерация обработки... ");

            if (FailureCounter >= WorkerOptions.MaxSubsequentFailures)
            {
                FailureCounter = 0;
                QueueIsEmpty = false;

                var cooldownPause = ApplyRetryAfter(GetCooldownDelay(CooldownCounter + 1), RetryAfter);
                RetryAfter = null;

                if (cooldownPause > WorkerOptions.MaxCooldownPause)
                {
                    logger.LogCritical("The cooldown pause of {notificationsWorkerCooldown} has exceeded the maximum of {maxCooldownPause}. Shutting down the worker", cooldownPause, WorkerOptions.MaxCooldownPause);
                    break;
                }

                CooldownCounter++;
                logger.LogWarning("The maximum number of subsequent failures has been reached. Entering cooldown for {notificationsWorkerCooldown}", cooldownPause);
                await Task.Delay(cooldownPause, stoppingToken);
            }

            if (QueueIsEmpty)
            {
                logger.LogDebug("Queue is empty, pausing before next reading.");
                await Task.Delay(WorkerOptions.EmptyPause, stoppingToken);
            }

            try
            {
                await RunIteration(stoppingToken);
            }
            // Чужая отмена (например, таймаут HTTP-клиента) — обычная ошибка итерации, а не остановка:
            // иначе джоба выйдет из цикла и канал на этой реплике замолчит до рестарта.
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Ошибка при запуске итерации SenderJobService<{senderJobName}>", JobName);
                SuccessCounter = 0;
                FailureCounter++;
            }
            finally
            {
                lastIterationFinishedAt = DateTimeOffset.UtcNow;
            }
        }
    }

    private bool IsSenderEnabled()
    {
        using var scope = serviceProvider.CreateScope();
        return scope.ServiceProvider.GetRequiredService<TSender>().Enabled;
    }

    private async Task RunIteration(CancellationToken stoppingToken)
    {
        RetryAfter = null;
        using var scope = serviceProvider.CreateScope();

        var notificationRepository = scope.ServiceProvider.GetRequiredService<INotificationRepository>();

        var channel = GetChannel<TSender>();
        var nextMessage = await notificationRepository.SelectNextNotificationForSending(channel);

        if (nextMessage is null)
        {
            QueueIsEmpty = true;
            return;
        }

        do
        {

            QueueIsEmpty = false;

            SendingResult sendingResult;

            try
            {
                var sender = scope.ServiceProvider.GetRequiredService<TSender>();
                stoppingToken.ThrowIfCancellationRequested();

                sendingResult = await sender.SendAsync(nextMessage, stoppingToken);
            }
            // Таймаут отправителя без остановки хоста — повторяемая ошибка сообщения, как любое другое исключение.
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Падение при отправке сообщения {messageId}", nextMessage.MessageId);
                sendingResult = SendingResult.RepeatableFailure();
            }

            if (sendingResult.IsSkipped)
            {
                // Отправка намеренно не выполнялась — это не ошибка сервиса: не трогаем счетчики
                // успехов/ошибок. В БД финального статуса «пропущено» нет, помечаем как неотправленное без ретраев.
                logger.LogInformation("Сообщение {messageId} намеренно не отправлено отправщиком {senderJobName}: {skipReason}", nextMessage.MessageId, JobName, sendingResult.Message);
                await notificationRepository.MarkSendingFailed(nextMessage.MessageId, channel);
                return; // Выходим, очищаем скоуп
            }

            if (sendingResult.Succeeded)
            {

                numberOfSuccessCounter.Add(1);
                SuccessCounter++;
                logger.LogInformation("Сообщение {messageId} отправлено через {senderJobName}", nextMessage.MessageId, JobName);

                if (SuccessCounter >= WorkerOptions.MinSubsequentSuccessesToStopFailureCounting)
                {
                    FailureCounter = 0;
                }

                if (SuccessCounter >= WorkerOptions.MinSubsequentSuccessesToStopCooldownCounting)
                {
                    CooldownCounter = 0;
                }

                await notificationRepository.MarkSendingSucceeded(nextMessage.MessageId, channel);
            }
            else
            {
                SuccessCounter = 0;
                FailureCounter++;

                if (sendingResult.Common)
                {
                    numberOfCommonFailuresCounter.Add(1);
                    logger.LogWarning("Произошла общая ошибка отправки при отправке сообщения {messageId}, возвращаем в очередь", nextMessage.MessageId);
                    FailureCounter = WorkerOptions.MaxSubsequentFailures; // Сразу выходим в кулдаун, не ждем пока накопятся ошибки.
                    RetryAfter = sendingResult.RetryAfter;
                    // Ошибка не связана с сообщением — не тратим его попытку, просто возвращаем в очередь.
                    var sendAfter = DateTimeOffset.UtcNow + ApplyRetryAfter(TimeSpan.Zero, RetryAfter);
                    await notificationRepository.MarkEnqueued(nextMessage.MessageId, channel, sendAfter, nextMessage.Attempts);
                }
                else if (nextMessage.Attempts <= WorkerOptions.MaxAttempts && sendingResult.Repeatable)
                {
                    numberOfIndividualFailuresCounter.Add(1);
                    var delay = ApplyRetryAfter(GetNextAttemptDelay(nextMessage), sendingResult.RetryAfter);
                    var momentOfNextAttempt = DateTimeOffset.UtcNow.Add(delay);
                    // увеличиваем общий счетчик ошибок по сообщению, если только проблема связана с ним
                    var nextAttempt = nextMessage.Attempts + 1;

                    logger.LogWarning("Сообщение {messageId} не получилось отправить, откладываем до {nextAttemptMoment}. Это будет попытка {attemptCount}", nextMessage.MessageId, momentOfNextAttempt, nextAttempt);
                    await notificationRepository.MarkEnqueued(nextMessage.MessageId, channel, momentOfNextAttempt, nextAttempt);

                }

                else
                {
                    mumberOfIndividualTerminalFailuresCounter.Add(1);
                    numberOfIndividualFailuresCounter.Add(1);
                    if (sendingResult.Repeatable)
                    {
                        logger.LogError("Сообщение {messageId} не получилось отправить, исчерпаны все {maxAttempts} попыток, помечаем как неуспешное", nextMessage.MessageId, WorkerOptions.MaxAttempts);
                    }
                    else
                    {
                        logger.LogError("Сообщение {messageId} не получилось отправить, ошибка неповторяемая, помечаем как неуспешное без ретраев (попытка {attemptCount})", nextMessage.MessageId, nextMessage.Attempts + 1);
                    }

                    await notificationRepository.MarkSendingFailed(nextMessage.MessageId, channel);
                }

                return; // При ошибке тоже выходим, очищаем скоуп
            }

            nextMessage = await notificationRepository.SelectNextNotificationForSending(channel);
        } while (nextMessage != null);
        QueueIsEmpty = true;
    }

    private static TimeSpan GetDelay(TimeSpan basePause, int counter, double hysteresisFactor)
    {
        var targetDelay = basePause * Math.Pow(counter, 2);
        return targetDelay + (targetDelay * hysteresisFactor * (Random.Shared.NextDouble() - 0.5));
    }

    private TimeSpan GetNextAttemptDelay(TargetedNotificationMessageForRecipient message)
        => GetNextAttemptDelay(WorkerOptions.BaseAttemptsPause, message.Attempts, WorkerOptions.HysteresisFactor);

    /// <summary>
    /// Пауза перед следующей попыткой: <c>(attempts + 1)² × basePause</c>. Считаем по номеру
    /// следующей попытки, а не по числу уже сделанных: иначе после первой неудачи (attempts = 0)
    /// пауза нулевая и ретрай уходит мгновенно (#4936).
    /// </summary>
    internal static TimeSpan GetNextAttemptDelay(TimeSpan basePause, int attempts, double hysteresisFactor)
        => GetDelay(basePause, attempts + 1, hysteresisFactor);

    internal static TimeSpan ApplyRetryAfter(TimeSpan existingDelay, TimeSpan? retryAfter)
        => retryAfter is { } delay && delay > existingDelay ? delay : existingDelay;

    /// <summary>
    /// Cooldown pause doubles with every subsequent cooldown, starting from <see cref="NotificationWorkerOptions.BaseCooldownPause"/>.
    /// Not capped: the caller decides what to do once it exceeds <see cref="NotificationWorkerOptions.MaxCooldownPause"/>.
    /// </summary>
    private TimeSpan GetCooldownDelay(int cooldownCounter)
    {
        var targetDelay = WorkerOptions.BaseCooldownPause * Math.Pow(2, cooldownCounter - 1);
        return targetDelay + (targetDelay * WorkerOptions.HysteresisFactor * (Random.Shared.NextDouble() - 0.5));
    }
}

public static class SenderServiceActivityHolder
{
    public const string ActivitySourceName = "SenderService";

    // Нужен отдельный маленький классик, так как SenderJobService — generic, и там было бы Х экземпляров
    public static readonly ActivitySource ActivitySource = new(ActivitySourceName);
}
