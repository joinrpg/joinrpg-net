using JoinRpg.Common.WebInfrastructure.Job;
using JoinRpg.Dal.JobService;
using Microsoft.Extensions.Hosting.Internal;

namespace JoinRpg.IdPortal.Test;

/// <summary>Без строки подключения к журналу хост стартует, но причину, по которой джобы молчат, называет сразу.</summary>
public class MissingJobsConnectionTest
{
    private readonly List<string> warnings = [];

    [Fact]
    public async Task HostWithJobs_WarnsWithConnectionStringName()
    {
        await StartAsync(connectionString: "", services => services.AddJob<SampleJob>());

        var warning = warnings.ShouldHaveSingleItem();
        warning.ShouldContain("DailyJob");
        warning.ShouldContain(nameof(SampleJob));
    }

    [Fact]
    public async Task HostWithoutJobs_DoesNotWarn()
    {
        await StartAsync(connectionString: "", _ => { });

        warnings.ShouldBeEmpty();
    }

    [Fact]
    public async Task ConnectionStringIsSet_DoesNotWarn()
    {
        await StartAsync("Host=localhost;database=any", services => services.AddJob<SampleJob>());

        warnings.ShouldBeEmpty();
    }

    private async Task StartAsync(string connectionString, Action<IServiceCollection> configure)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection([new("ConnectionStrings:DailyJob", connectionString)])
            .Build();
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.AddProvider(new WarningCollector(warnings)));
        services.AddJobsDal(configuration, new HostingEnvironment { EnvironmentName = Environments.Production });
        // После AddJobsDal: порядок регистраций не важен.
        configure(services);

        await using var provider = services.BuildServiceProvider();
        foreach (var hostedService in provider.GetServices<IHostedService>().Where(s => s.GetType().Assembly == typeof(Registrations).Assembly))
        {
            await hostedService.StartAsync(CancellationToken.None);
        }
    }

    private sealed class SampleJob : IJob
    {
        public Task RunOnce(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class WarningCollector(List<string> warnings) : ILoggerProvider, ILogger
    {
        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel == LogLevel.Warning;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
            {
                warnings.Add(formatter(state, exception));
            }
        }

        public void Dispose() { }
    }
}
