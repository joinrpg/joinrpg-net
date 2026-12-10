using Microsoft.Extensions.Logging;

namespace JoinRpg.Common.WebInfrastructure.Job;

/// <summary>
/// Хост бесконечных джоб: после старта приложения находит все зарегистрированные джобы
/// (маркеры <see cref="RegisteredContinuousJob"/> из <c>AddContinuousJob</c>) и запускает каждую.
/// Порядок вызовов <c>AddContinuousJob</c> при конфигурации сервисов не важен.
/// </summary>
internal class ContinuousJobsHost(
    IServiceProvider serviceProvider,
    ILogger<ContinuousJobsHost> logger,
    IHostApplicationLifetime hostApplicationLifetime,
    IEnumerable<RegisteredContinuousJob> registeredJobs) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await hostApplicationLifetime.WaitForAppStartup(stoppingToken);
        await Task.WhenAll(registeredJobs.Select(job => RunJob(job.JobType, stoppingToken)));
    }

    /// <summary>
    /// Запуск одной джобы. Исключение джобы не вылетает наружу: в .NET 11 упавший BackgroundService
    /// останавливает хост целиком, а упавшая джоба не должна ронять приложение и соседние джобы.
    /// </summary>
    private async Task RunJob(Type jobType, CancellationToken stoppingToken)
    {
        var jobName = jobType.FullName!;
        try
        {
            // Уходим с потока старта: синхронная часть джобы не должна задерживать запуск соседних.
            await Task.Yield();
            var job = (IContinuousJob)serviceProvider.GetRequiredService(jobType);
            logger.LogInformation("Запускаем бесконечную джобу {jobName}", jobName);
            await job.ExecuteAsync(stoppingToken);
            logger.LogInformation("Бесконечная джоба {jobName} завершилась", jobName);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Штатная остановка хоста.
        }
        catch (Exception ex)
        {
            logger.LogCritical(ex, "Бесконечная джоба {jobName} упала и больше не запускается", jobName);
        }
    }
}
