using System.Reflection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JoinRpg.Common.WebInfrastructure.Job;

/// <summary>
/// Единый планировщик ежедневных джоб: на старте находит все зарегистрированные джобы
/// (маркеры <see cref="RegisteredJob"/> из <c>AddJob</c>) и для каждой ждёт её плановое время
/// (полночь UTC плюс <see cref="JobDelayAttribute"/>).
/// Порядок вызовов <c>AddJob</c> при конфигурации сервисов не важен.
/// </summary>
internal class MidnightJobsScheduler(
    IServiceProvider serviceProvider,
    ILogger<MidnightJobsScheduler> logger,
    IHostApplicationLifetime hostApplicationLifetime,
    IOptionsMonitor<JobsOptions> options,
    TimeProvider timeProvider,
    IEnumerable<RegisteredJob> registeredJobs) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await hostApplicationLifetime.WaitForAppStartup(stoppingToken);
        await Task.WhenAll(registeredJobs.Select(job => RunJobLoop(job.JobType, stoppingToken)));
    }

    private async Task RunJobLoop(Type jobType, CancellationToken stoppingToken)
    {
        DateOnly? lastDayOfRun = null;
        while (!stoppingToken.IsCancellationRequested)
        {
            var delay = jobType.GetCustomAttribute<JobDelayAttribute>()?.Delay;

            var dayOfRun = await WaitUntilNextRun(delay, lastDayOfRun, stoppingToken);
            lastDayOfRun = dayOfRun;

            logger.LogInformation("Время запуска джобы... ");
            stoppingToken.ThrowIfCancellationRequested();

            await RunScheduledOnce(jobType, dayOfRun, stoppingToken);
        }
    }

    /// <summary>
    /// Один плановый запуск: проверка выключения конфигом, запись в журнал DailyJobRuns, запуск джобы.
    /// Инфраструктурные ошибки (журнал, скоуп, конфиг) не вылетают наружу: в .NET 11 упавший
    /// BackgroundService останавливает хост целиком, а джоба должна просто не состояться.
    /// </summary>
    internal async Task RunScheduledOnce(Type jobType, DateOnly dayOfRun, CancellationToken stoppingToken)
    {
        var jobName = jobType.FullName!;

        try
        {
            // Настройка читается на каждом запуске: изменение перезагружаемого конфига подхватывается без рестарта.
            if (options.CurrentValue.IsDisabled(jobType))
            {
                // Строку в DailyJobRuns не пишем: после включения джоба отработает на ближайшем плановом запуске.
                logger.LogWarning("Skipping running {jobName}: disabled by configuration {section}:Disabled", jobName, JobsOptions.SectionName);
                return;
            }

            using var scope = serviceProvider.CreateScope();
            using var activity = BackgroundServiceActivity.ActivitySource.StartActivity($"Run of {jobName}");
            activity?.AddTag("jobName", jobName);
            var jobRepository = scope.ServiceProvider.GetRequiredService<IJobRepository>();

            var jobId = new JobId(jobName, dayOfRun);
            if (await jobRepository.TryInsertJobRecord(jobId))
            {
                logger.LogInformation("Will start {jobName} on this instance", jobName);
                try
                {
                    var jobRunner = scope.ServiceProvider.GetRequiredService<IEnumerable<IJobRunner>>().Single(r => r.JobType == jobType);
                    await jobRunner.RunJob(scope, stoppingToken);
                    _ = await jobRepository.TrySetJobCompleted(jobId);
                    logger.LogInformation("Successfully complete {jobName} on this instance", jobName);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Error running {jobName}", jobName);
                    try
                    {
                        _ = await jobRepository.TrySetJobFailed(jobId);
                    }
                    catch (Exception markEx)
                    {
                        // Джоба упала, скорее всего, из-за той же недоступной БД — запись о неуспехе тоже может падать.
                        logger.LogError(markEx, "Failed to record failure of {jobName} in DailyJobRuns journal", jobName);
                    }
                }
            }
            else
            {
                logger.LogInformation("Skipping running {jobName} as it already running at another instance", jobName);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Error preparing scheduled run of {jobName}", jobName);
        }
    }

    private async Task<DateOnly> WaitUntilNextRun(TimeSpan? delay, DateOnly? lastDayOfRun, CancellationToken stoppingToken)
    {
        var now = timeProvider.GetUtcNow();
        var (dayOfRun, startAt) = GetNextRun(
            now,
            delay,
            TimeSpan.FromMilliseconds(Random.Shared.Next(5 * 1000)), //let's different pods to start daily jobs at different times
            lastDayOfRun);
        logger.LogDebug("Время запуска джобы для нас будет {specialMidnight}", startAt);
        await Task.Delay(startAt - now, timeProvider, stoppingToken);
        return dayOfRun;
    }

    /// <summary>
    /// Следующий плановый запуск: сегодня, если его время ещё не наступило, иначе завтра. Без проверки сегодняшнего
    /// дня рестарт между полуночью и <paramref name="delay"/> молча отменял бы сегодняшний запуск.
    /// И момент запуска, и день для журнала DailyJobRuns считаются по UTC,
    /// а не по таймзоне контейнера: иначе экземпляры с разной таймзоной запишут один запуск под разными днями,
    /// и блокировка «один запуск в сутки» не сработает.
    /// </summary>
    /// <param name="now">Текущий момент.</param>
    /// <param name="delay">Сдвиг запуска от полуночи UTC.</param>
    /// <param name="jitter">Случайная добавка, своя на каждый вызов.</param>
    /// <param name="lastDayOfRun">
    /// День, который этот экземпляр уже отработал; второй раз он не планируется. Иначе после быстрой джобы
    /// новый <paramref name="jitter"/> мог бы снова поставить сегодняшнее время в будущее.
    /// </param>
    internal static (DateOnly DayOfRun, DateTimeOffset StartAt) GetNextRun(DateTimeOffset now, TimeSpan? delay, TimeSpan jitter, DateOnly? lastDayOfRun)
    {
        var midnight = new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero); // сегодняшняя полночь UTC
        var today = DateOnly.FromDateTime(midnight.UtcDateTime);
        var startAt = midnight
            .Add(delay ?? TimeSpan.FromSeconds(5)) // Если ничего нет, запускаем через 5 секунд
            .Add(jitter);

        return startAt > now && lastDayOfRun != today
            ? (today, startAt)
            : (today.AddDays(1), startAt.AddDays(1));
    }
}
