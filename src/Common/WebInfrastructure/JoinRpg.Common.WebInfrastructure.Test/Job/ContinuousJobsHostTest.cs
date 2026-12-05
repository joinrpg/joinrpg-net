using JoinRpg.Common.WebInfrastructure.Job;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;
using Xunit;

namespace JoinRpg.Common.WebInfrastructure.Test.Job;

public class ContinuousJobsHostTest
{
    private class RunningJob : IContinuousJob
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            Started.SetResult();
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
    }

    private class ThrowingJob : IContinuousJob
    {
        public Task ExecuteAsync(CancellationToken stoppingToken) => throw new InvalidOperationException("Сбой джобы");
    }

    private static IHost BuildHost(Action<IServiceCollection> configure)
    {
        var builder = Host.CreateApplicationBuilder();
        _ = builder.Services.AddContinuousJobs();
        configure(builder.Services);
        return builder.Build();
    }

    [Fact]
    public async Task Job_StartsAfterHostStart_AndStopsWithHost()
    {
        using var host = BuildHost(services => services.AddContinuousJob<RunningJob>());
        var job = host.Services.GetRequiredService<RunningJob>();

        await host.StartAsync();
        await job.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        await host.StopAsync().WaitAsync(TimeSpan.FromSeconds(5));
    }

    // В .NET 11 упавший BackgroundService останавливает хост целиком — упавшая джоба не должна.
    [Fact]
    public async Task ThrowingJob_DoesNotStopHost_NorNeighbour()
    {
        using var host = BuildHost(services => services
            .AddContinuousJob<ThrowingJob>()
            .AddContinuousJob<RunningJob>());
        var neighbour = host.Services.GetRequiredService<RunningJob>();
        var hosted = host.Services.GetServices<IHostedService>().OfType<ContinuousJobsHost>().Single();

        await host.StartAsync();
        await neighbour.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        host.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping.IsCancellationRequested.ShouldBeFalse();
        hosted.ExecuteTask!.IsCompleted.ShouldBeFalse();

        await host.StopAsync().WaitAsync(TimeSpan.FromSeconds(5));
        hosted.ExecuteTask.IsCompletedSuccessfully.ShouldBeTrue();
    }

    [Fact]
    public void AddContinuousJob_Twice_Throws()
    {
        var services = new ServiceCollection().AddContinuousJob<RunningJob>();

        _ = Should.Throw<InvalidOperationException>(() => services.AddContinuousJob<RunningJob>());
    }
}
