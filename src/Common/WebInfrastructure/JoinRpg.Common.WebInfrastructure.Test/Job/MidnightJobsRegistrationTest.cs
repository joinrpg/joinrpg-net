using JoinRpg.Common.WebInfrastructure.Job;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;
using Xunit;

namespace JoinRpg.Common.WebInfrastructure.Test.Job;

public class MidnightJobsRegistrationTest
{
    private class HostImpersonator : IJobImpersonator
    {
        public void StartAsRobot() { }

        public void Stop() { }
    }

    [Fact]
    public void WithoutHostImpersonator_UsesNoop()
    {
        using var provider = new ServiceCollection().AddMidnightJobs().BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();

        _ = scope.ServiceProvider.GetRequiredService<IJobImpersonator>().ShouldBeOfType<NoopJobImpersonator>();
    }

    // AddJoinWebPlatform уже вызывает AddMidnightJobs; явный вызов хоста не должен задваивать DailyJobs:Disabled.
    [Fact]
    public void AddMidnightJobs_Twice_DoesNotDuplicateDisabledList()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [$"{JobsOptions.SectionName}:Disabled:0"] = "SomeJob" })
            .Build();
        using var provider = new ServiceCollection()
            .AddSingleton<IConfiguration>(configuration)
            .AddMidnightJobs()
            .AddMidnightJobs()
            .BuildServiceProvider();

        provider.GetRequiredService<IOptions<JobsOptions>>().Value.Disabled.ShouldHaveSingleItem();
    }

    // Хост может зарегистрировать свою имперсонацию и до, и после AddJoinWebPlatform — его реализация должна побеждать.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void HostImpersonator_OverridesNoop(bool hostRegistersFirst)
    {
        var services = new ServiceCollection();
        if (hostRegistersFirst)
        {
            _ = services.AddScoped<IJobImpersonator, HostImpersonator>().AddMidnightJobs();
        }
        else
        {
            _ = services.AddMidnightJobs().AddScoped<IJobImpersonator, HostImpersonator>();
        }

        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();

        _ = scope.ServiceProvider.GetRequiredService<IJobImpersonator>().ShouldBeOfType<HostImpersonator>();
    }
}
