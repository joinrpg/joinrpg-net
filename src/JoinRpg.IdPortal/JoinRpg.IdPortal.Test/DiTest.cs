using JoinRpg.Common.WebInfrastructure.Job;
using JoinRpg.IdPortal.OAuthServer;

namespace JoinRpg.IdPortal.Test;

public class DiTest
{
    private const string AnyConnectionString = "Host=localhost;database=any";

    /// <param name="dailyJobConnectionString">Журнала джоб в чужом окружении может не быть — старт от этого не падает.</param>
    [Theory]
    [InlineData(AnyConnectionString)]
    [InlineData("")]
    public void Container_Should_Build(string dailyJobConnectionString)
    {
        var builder = CreateBuilder(dailyJobConnectionString);

        var provider = builder.Services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });

        using var scope = provider.CreateScope();

        scope.ServiceProvider.ShouldNotBeNull();
    }

    /// <summary>
    /// Список закрытый: IdPortal подключает общие с Portal модули, и джоба Portal, попавшая сюда вместе с ними,
    /// соревновалась бы с Portal за запуск.
    /// </summary>
    [Fact]
    public void OnlyPruneJobIsRegistered()
    {
        using var provider = CreateBuilder(AnyConnectionString).Services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        provider.GetServices<RegisteredJob>().Select(j => j.JobType).ShouldBe([typeof(PruneOAuthTokensJob)]);
        scope.ServiceProvider.GetServices<IJobRunner>().Select(r => r.JobType).ShouldBe([typeof(PruneOAuthTokensJob)]);
        scope.ServiceProvider.GetService<IJobRepository>().ShouldNotBeNull();
    }

    private static WebApplicationBuilder CreateBuilder(string dailyJobConnectionString)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration["ConnectionStrings:DailyJob"] = dailyJobConnectionString;
        builder.ConfigureServices();
        return builder;
    }
}
