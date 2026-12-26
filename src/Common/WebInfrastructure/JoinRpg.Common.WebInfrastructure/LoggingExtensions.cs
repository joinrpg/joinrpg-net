using JoinRpg.Common.WebInfrastructure.Logging;
using Serilog;

namespace JoinRpg.Common.WebInfrastructure;

/// <summary>
/// Подключение логирования HTTP-запросов и Serilog.
/// </summary>
public static class LoggingExtensions
{
    /// <summary>
    /// Включает Serilog-логирование запросов с обогащением из запроса. Успешные запросы health-чеков
    /// пишутся с уровнем Verbose, ошибки и 5xx — с Error.
    /// </summary>
    public static IApplicationBuilder UseJoinRequestLogging(this IApplicationBuilder app)
    {
        return app.UseSerilogRequestLogging(opts =>
        {
            opts.EnrichDiagnosticContext = SerilogWebRequestHelper.EnrichFromRequest;
            opts.GetLevel = SerilogWebRequestHelper.ExcludeHealthChecks;
        });
    }

    /// <summary>
    /// Подключает Serilog к хосту. Настройки читаются из секции <c>Logging</c> (<see cref="SerilogOptions"/>)
    /// и считаются заданными.
    /// </summary>
    public static IHostBuilder UseJoinSerilog(this IHostBuilder host, string appname)
    {
        return host.UseSerilog((context, _, configuration) =>
        {
            var loggerOptions = context.Configuration.GetSection("Logging").Get<SerilogOptions>();

            configuration.ConfigureLogger(loggerOptions!, appname);
        });
    }

}
