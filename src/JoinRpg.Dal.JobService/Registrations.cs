using JoinRpg.Common.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace JoinRpg.Dal.JobService;

public static class Registrations
{
    internal const string ConnectionStringName = "DailyJob";

    public static void AddJobsDal(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        // Без строки подключения репозиторий не регистрируем: проверка DI в Development уронила бы старт.
        // Джобы в таком окружении не запускаются, о чём хост предупреждает при старте.
        if (services.AddJoinEfCoreDbContext<JobScheduleDataDbContext>(configuration, environment, ConnectionStringName, optionsBuilder: null, includeInReadyHealthCheck: false))
        {
            services.AddTransient<IJobRepository, JobRepository>();
        }
        else
        {
            services.AddHostedService<MissingJobsConnectionWarning>();
        }
    }
}
