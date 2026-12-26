using System.Reflection;
using JoinRpg.Common.Telegram;
using JoinRpg.Common.WebInfrastructure.Job;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace JoinRpg.Common.WebInfrastructure;

/// <summary>
/// Подключение OpenTelemetry: трассировка и метрики (метрики экспортируются в Prometheus).
/// </summary>
public static class OpenTelemetryRegistration
{
    /// <summary>
    /// Подключает трассировку (HTTP-клиент, ASP.NET Core, источники <paramref name="sourceNames"/> и источник фоновых джоб)
    /// и метрики: meter с именем <paramref name="serviceName"/>, общие meter-ы JoinRpg, Telegram и WebInfrastructure,
    /// ASP.NET Core (hosting, rate limiting), HTTP-клиента и DNS-резолва. <paramref name="serviceName"/> также
    /// попадает в ресурс как имя сервиса.
    /// </summary>
    public static void AddJoinOpenTelemetry(this IServiceCollection services, string serviceName, params IEnumerable<string> sourceNames)
    {
        _ = services.AddOpenTelemetry()
            .ConfigureResource(builder
            => builder.AddService(serviceName: serviceName, serviceVersion: Assembly.GetEntryAssembly()!.GetName().Version?.ToString()))
            .WithTracing(tracing =>
            {
                foreach (var sourceName in sourceNames)
                {
                    tracing.AddSource(sourceName);
                }
                // Активности фоновых джоб (AddMidnightJobs) — источник подключаем всегда, хосту передавать его не нужно.
                tracing.AddSource(BackgroundServiceActivity.ActivitySourceName);
                tracing
                .AddHttpClientInstrumentation()
                .AddAspNetCoreInstrumentation();
            })
            .WithMetrics(metrics =>
            {
                metrics
                    .AddMeter(serviceName)
                    // Общий meter приложений JoinRpg: в него пишут SenderJobService, NotificationsRepository и др.,
                    // независимо от имени приложения
                    .AddMeter("JoinRpg")
                    .AddMeter(WebInfrastructureMetrics.MeterName)
                    .AddMeter(TelegramDiagnostics.MeterName)
                    // Метрики rate limiting middleware (active_leases, queued_requests, rejected-запросы)
                    .AddMeter("Microsoft.AspNetCore.RateLimiting")
                    // Metrics provides by ASP.NET Core in .NET 8
                    .AddMeter("Microsoft.AspNetCore.Hosting")
                    // Метрики исходящих HTTP-соединений (open_connections, request.time_in_queue) — диагностика залипших соединений/прокси
                    .AddMeter("System.Net.Http")
                    // Длительность DNS-резолва
                    .AddMeter("System.Net.NameResolution")
                    .AddPrometheusExporter();
            });
    }
}
