using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace JoinRpg.Dal.JobService;

/// <summary>
/// Регистрируется вместо журнала, когда строки подключения к нему нет: при старте называет причину, по которой
/// джобы не будут запускаться. Ошибка планировщика в плановое время о строке подключения не знает.
/// </summary>
internal class MissingJobsConnectionWarning(
    IEnumerable<RegisteredJob> registeredJobs,
    ILogger<MissingJobsConnectionWarning> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        var jobs = registeredJobs.Select(j => j.JobType.Name).Order().ToList();
        if (jobs.Count > 0)
        {
            logger.LogWarning(
                "Не задана строка подключения {connectionStringName}: журнала джоб нет, по расписанию не запустятся {jobs}",
                Registrations.ConnectionStringName,
                jobs);
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
