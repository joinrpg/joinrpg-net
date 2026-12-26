using Microsoft.Extensions.DependencyInjection.Extensions;

namespace JoinRpg.Common.WebInfrastructure.Job;

/// <summary>
/// Регистрация планировщика ежедневных джоб.
/// </summary>
public static class MidnightJobsRegistration
{
    /// <summary>
    /// Регистрирует единый планировщик ежедневных джоб: ждёт полночь UTC для каждой джобы,
    /// зарегистрированной через <c>AddJob</c> (пакет JoinRpg.Common.WebInfrastructure.Interfaces),
    /// и запускает её at-most-once в сутки через <see cref="IJobRepository"/>.
    /// Вызывается из <c>AddJoinWebPlatform</c>; порядок относительно <c>AddJob</c> не важен, повторный вызов безвреден.
    /// Имперсонация по умолчанию пустая — хост перекрывает её своей реализацией <see cref="IJobImpersonator"/>.
    /// </summary>
    public static IServiceCollection AddMidnightJobs(this IServiceCollection services)
    {
        // Повторный BindConfiguration дописал бы элементы DailyJobs:Disabled к массиву ещё раз.
        if (services.Any(d => d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(MidnightJobsScheduler)))
        {
            return services;
        }

        _ = services.AddOptions<JobsOptions>().BindConfiguration(JobsOptions.SectionName);
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddScoped<IJobImpersonator, NoopJobImpersonator>();
        services.TryAddScoped<IJobRunnerFactory, JobRunnerFactory>();
        _ = services.AddHostedService<JobsOptionsCheck>();
        _ = services.AddHostedService<MidnightJobsScheduler>();
        return services;
    }
}
