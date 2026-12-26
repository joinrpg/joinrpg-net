namespace JoinRpg.Common.WebInfrastructure.Job;

/// <summary>
/// Регистрация хоста непрерывных джоб.
/// </summary>
public static class ContinuousJobsRegistration
{
    /// <summary>
    /// Регистрирует хост бесконечных джоб: после старта приложения запускает каждую джобу,
    /// зарегистрированную через <c>AddContinuousJob</c> (пакет JoinRpg.Common.WebInfrastructure.Interfaces).
    /// Вызывается из <c>AddJoinWebPlatform</c>; порядок относительно <c>AddContinuousJob</c> не важен, повторный вызов безвреден.
    /// </summary>
    public static IServiceCollection AddContinuousJobs(this IServiceCollection services)
        => services.AddHostedService<ContinuousJobsHost>();
}
