using System.Diagnostics;
using System.Net;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.WebInfrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace JoinRpg.Common.Telegram.Test;

/// <summary>
/// Регрессия на #5302: ошибка Telegram API должна становиться диагнозом health check,
/// а caller cancellation должен оставаться отменой, а не поломкой Telegram.
/// </summary>
public class HealthCheckTelegramTest
{
    [Fact]
    public async Task DisabledTelegramIsDegraded()
    {
        var result = await RunCheck(new TelegramBotInfoDisabled());

        result.Status.ShouldBe(HealthStatus.Degraded);
    }

    [Fact]
    public async Task WorkingTelegramIsHealthy()
    {
        var result = await RunCheck(new TelegramBotInfoSucceeded(new TelegramBotInfo(new TelegramChatId(123456), "joinrpg_bot")));

        result.Status.ShouldBe(HealthStatus.Healthy);
        result.Description.ShouldNotBeNull().ShouldContain("joinrpg_bot");
    }

    [Fact]
    public async Task FailedTelegramIsUnhealthy()
    {
        var error = new TelegramError(
            TelegramErrorKind.AuthenticationFailed,
            HttpStatusCode: 401,
            TelegramErrorCode: 401,
            Description: "Unauthorized",
            RetryAfter: null);

        var result = await RunCheck(new TelegramBotInfoFailed(error));

        result.Status.ShouldBe(HealthStatus.Unhealthy);
        result.Description.ShouldNotBeNull().ShouldContain("401");
    }

    [Fact]
    public async Task HangingTelegramIsCancelledByToken()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        _ = await Should.ThrowAsync<OperationCanceledException>(
            () => RunCheck(new HangingTelegramBotInfoProvider(), cts.Token));
    }

    [Fact]
    public void AddJoinRpgTelegramHealthCheck_DoesNotAddReadyTag()
    {
        var services = new ServiceCollection()
            .AddJoinRpgTelegramHealthCheck();
        using var provider = services.BuildServiceProvider();

        var registrations = provider.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value.Registrations;
        var registration = registrations.Single(x => x.Name == "Telegram client");

        registration.Tags.ShouldNotContain("ready");
    }

    [Fact]
    public async Task HostWithoutTelegram_IsHealthyNotConfigured()
    {
        // Чек регистрируется всем хостам платформы (AddJoinWebPlatform), даже без AddJoinRpgTelegram
        using var provider = new ServiceCollection()
            .AddLogging()
            .AddJoinRpgTelegramHealthCheck()
            .BuildServiceProvider();

        var report = await provider.GetRequiredService<HealthCheckService>().CheckHealthAsync();

        var result = report.Entries["Telegram client"];
        result.Status.ShouldBe(HealthStatus.Healthy);
        result.Description.ShouldBe("Not configured");
    }

    [Fact]
    public async Task PortalTelegramComposition_HealthCheckResolvesRealFactoryAndCallsGetMe()
    {
        var handler = CreateSuccessHandler();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Telegram:BotId"] = "123",
            ["Telegram:BotSecret"] = "bot-secret",
        }).Build();
        var services = new ServiceCollection()
            .AddLogging()
            .AddJoinRpgTelegram(configuration)
            .AddJoinRpgTelegramHealthCheck();
        _ = services.AddHttpClient(TelegramHttpClientFactory.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => handler);
        using var provider = services.BuildServiceProvider();
        var healthCheckService = provider.GetRequiredService<HealthCheckService>();

        var report = await healthCheckService.CheckHealthAsync();

        report.Entries.Count.ShouldBe(1);
        var result = report.Entries["Telegram client"];
        result.Status.ShouldBe(HealthStatus.Healthy);
        result.Description.ShouldNotBeNull().ShouldContain("joinrpg_bot");
        handler.Requests.ShouldHaveSingleItem().RequestUri.ShouldNotBeNull().AbsolutePath.ShouldBe("/bot123:bot-secret/getMe");
    }

    [Fact]
    public void WebInfrastructure_ReferencesTelegramContractsButNotImplementation()
    {
        var references = typeof(TelegramIntegrationRegistration).Assembly.GetReferencedAssemblies()
            .Select(assembly => assembly.Name)
            .ToArray();

        references.ShouldContain("JoinRpg.Common.Telegram.Interfaces");
        references.ShouldNotContain("JoinRpg.Common.Telegram");
    }

    [Fact]
    public void TelegramImplementation_DoesNotReferenceOpenTelemetry()
    {
        var references = typeof(TelegramBotInfoProvider).Assembly.GetReferencedAssemblies()
            .Select(assembly => assembly.Name)
            .ToArray();

        references.ShouldNotContain(name => name != null && name.StartsWith("OpenTelemetry", StringComparison.Ordinal));
    }

    [Fact]
    public async Task GetMeAsync_WhenDisabled_ReturnsDisabledWithoutHttpRequest()
    {
        var handler = CreateSuccessHandler();
        var provider = CreateBotInfoProvider(handler, new TelegramBotOptions { Enabled = false });

        var result = await provider.GetMeAsync();

        result.ShouldBe(new TelegramBotInfoDisabled());
        handler.Requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetMeAsync_WithSuccess_ReturnsOwnBotInfo()
    {
        var handler = CreateSuccessHandler();
        var provider = CreateBotInfoProvider(handler);

        var result = await provider.GetMeAsync();

        result.ShouldBe(new TelegramBotInfoSucceeded(new TelegramBotInfo(new TelegramChatId(123456), "joinrpg_bot")));
        var request = handler.Requests.ShouldHaveSingleItem();
        request.RequestUri.ShouldNotBeNull().AbsolutePath.ShouldBe("/bot123:bot-secret/getMe");
    }

    [Fact]
    public async Task GetMeAsync_WithBotApiError_ReturnsClassifiedFailure()
    {
        var handler = new TelegramBotApiTestHandler(
            HttpStatusCode.Unauthorized,
            """{"ok":false,"error_code":401,"description":"Unauthorized"}""");
        var provider = CreateBotInfoProvider(handler);

        var result = await provider.GetMeAsync();

        var failure = result.ShouldBeOfType<TelegramBotInfoFailed>();
        failure.Error.Kind.ShouldBe(TelegramErrorKind.AuthenticationFailed);
        failure.Error.HttpStatusCode.ShouldBe(401);
        failure.Error.TelegramErrorCode.ShouldBe(401);
        failure.Error.Description.ShouldBe("Unauthorized");
        handler.Requests.Count.ShouldBe(1);
    }

    [Fact]
    public async Task GetMeAsync_WithTransportError_ReturnsTemporaryUnavailable()
    {
        var handler = new TelegramBotApiTestHandler(new HttpRequestException("Connection refused"));
        var provider = CreateBotInfoProvider(handler);

        var result = await provider.GetMeAsync();

        var failure = result.ShouldBeOfType<TelegramBotInfoFailed>();
        failure.Error.Kind.ShouldBe(TelegramErrorKind.TemporaryUnavailable);
        failure.Error.Description.ShouldBe("Connection refused");
        handler.Requests.Count.ShouldBe(1);
    }

    [Fact]
    public async Task GetMeAsync_WithCallerCancellation_PropagatesOperationCanceledException()
    {
        var handler = new TelegramBotApiTestHandler(async cancellationToken =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            throw new UnreachableException();
        });
        var provider = CreateBotInfoProvider(handler);
        using var callerCancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        _ = await Should.ThrowAsync<OperationCanceledException>(
            () => provider.GetMeAsync(callerCancellation.Token));

        callerCancellation.IsCancellationRequested.ShouldBeTrue();
        handler.Requests.Count.ShouldBe(1);
    }

    private static async Task<HealthReportEntry> RunCheck(
        TelegramBotInfoResult result,
        CancellationToken cancellationToken = default)
        => await RunCheck(new StubTelegramBotInfoProvider(result), cancellationToken);

    private static async Task<HealthReportEntry> RunCheck(
        ITelegramBotInfoProvider botInfoProvider,
        CancellationToken cancellationToken = default)
    {
        var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<ITelegramServiceFactory>(new DefaultOnlyFactory(botInfoProvider))
            .AddJoinRpgTelegramHealthCheck();
        using var provider = services.BuildServiceProvider();
        var healthCheckService = provider.GetRequiredService<HealthCheckService>();

        var report = await healthCheckService.CheckHealthAsync(cancellationToken);

        return report.Entries["Telegram client"];
    }

    private static TelegramBotApiTestHandler CreateSuccessHandler()
        => new(
            HttpStatusCode.OK,
            """{"ok":true,"result":{"id":123456,"is_bot":true,"first_name":"Bot","username":"joinrpg_bot"}}""");

    private static TelegramBotInfoProvider CreateBotInfoProvider(
        TelegramBotApiTestHandler handler,
        TelegramBotOptions? options = null)
    {
        var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://api.telegram.org"),
            Timeout = TimeSpan.FromSeconds(10),
        };
        return new TelegramBotInfoProvider(
            Options.Create(options ?? new TelegramBotOptions { BotId = new TelegramChatId(123), BotSecret = "bot-secret" }),
            new SingleHttpClientFactory(httpClient));
    }

    private sealed class SingleHttpClientFactory(HttpClient httpClient) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name)
        {
            name.ShouldBe(TelegramHttpClientFactory.HttpClientName);
            return httpClient;
        }
    }

    private sealed class DefaultOnlyFactory(ITelegramBotInfoProvider botInfoProvider) : ITelegramServiceFactory
    {
        public ITelegramBotInfoProvider GetBotInfo(TelegramBotKey? botKey = null)
        {
            if (botKey is not null)
            {
                throw new ArgumentException("Health check must use the default bot.", nameof(botKey));
            }
            return botInfoProvider;
        }

        public ITelegramSender GetSender(TelegramBotKey? botKey = null) => throw new NotSupportedException();
    }

    private abstract class GetMeOnlyBotInfoProvider : ITelegramBotInfoProvider
    {
        public abstract Task<TelegramBotInfoResult> GetMeAsync(CancellationToken cancellationToken = default);

        public Task<TelegramRecentChatsResult> GetRecentChatsAsync(CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<TelegramChatAccessResult> CheckAccessAsync(
            PrimitiveTypes.TelegramChatId chatId,
            CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<TelegramChatInfoResult> GetChatAsync(
            PrimitiveTypes.TelegramChatId chatId,
            CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<TelegramChatInfoResult> GetChatAsync(string username, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }

    private sealed class StubTelegramBotInfoProvider(TelegramBotInfoResult result) : GetMeOnlyBotInfoProvider
    {
        public override Task<TelegramBotInfoResult> GetMeAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(result);
    }

    private sealed class HangingTelegramBotInfoProvider : GetMeOnlyBotInfoProvider
    {
        public override async Task<TelegramBotInfoResult> GetMeAsync(CancellationToken cancellationToken = default)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            throw new UnreachableException();
        }
    }
}
