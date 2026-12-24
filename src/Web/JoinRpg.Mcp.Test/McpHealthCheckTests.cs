using System.Net;
using JoinRpg.Common.WebInfrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace JoinRpg.Mcp.Test;

/// <summary>
/// Пока MCP выключался молча, «выключен» и «сломан» выглядели снаружи одинаково — 404 на /mcp
/// и ни строчки в логах. Так он и уехал на dev незамеченным. Health check делает состояние
/// наблюдаемым.
/// </summary>
public class McpHealthCheckTests
{
    private static readonly JoinRpgHostNamesOptions HostNames = new()
    {
        MainHost = "dev.joinrpg.ru",
        IdHost = "devid.joinrpg.ru",
        KogdaIgraHost = "dev.kogda-igra.ru",
        RatingHost = "rating.bastilia.ru",
    };

    private const string Secret = "s3cret";

    /// <summary>client_id обязан совпадать с ресурсом, иначе интроспекция отвергнет любой токен.</summary>
    private static readonly McpResourceOptions Configured = new()
    {
        ClientId = "https://dev.joinrpg.ru/mcp",
        ClientSecret = Secret,
    };

    [Fact]
    public async Task NotConfigured_HealthCheckReportsDegraded()
    {
        var report = await RunHealthCheckAsync(mcpOptions: null);

        var entry = report.Entries[McpRegistration.McpHealthCheckName];
        entry.Status.ShouldBe(HealthStatus.Degraded);
        entry.Description.ShouldNotBeNull().ShouldContain("выключен");
    }

    [Fact]
    public async Task SecretMissing_HealthCheckReportsDegraded()
    {
        // Половинчатая конфигурация — самый коварный случай: ClientId задан, секрет забыли.
        var report = await RunHealthCheckAsync(new McpResourceOptions { ClientId = "portal-mcp", ClientSecret = "" });

        var entry = report.Entries[McpRegistration.McpHealthCheckName];
        entry.Status.ShouldBe(HealthStatus.Degraded);
        entry.Description.ShouldNotBeNull().ShouldContain("выключен");
    }

    /// <summary>
    /// Degraded не должен превращаться в 503 и ронять readiness: сайт без MCP продолжает
    /// работать. Проверка не помечена тегом ready именно поэтому.
    /// </summary>
    [Fact]
    public async Task Disabled_DoesNotAffectReadiness()
    {
        var report = await RunHealthCheckAsync(mcpOptions: null);

        report.Entries[McpRegistration.McpHealthCheckName].Tags.ShouldNotContain("ready");
    }

    [Fact]
    public async Task IntrospectionAccepted_IsHealthy()
    {
        var idPortal = new FakeIdPortal(HttpStatusCode.OK, """{"active": false}""");

        var entry = await RunConfiguredAsync(idPortal);

        entry.Status.ShouldBe(HealthStatus.Healthy);
        entry.Description.ShouldNotBeNull().ShouldContain("включён");
        idPortal.LastUri.ShouldBe(new Uri("https://devid.joinrpg.ru/connect/introspect"));
        idPortal.LastBody.ShouldNotBeNull().ShouldContain("client_id=https%3A%2F%2Fdev.joinrpg.ru%2Fmcp");
        idPortal.LastBody.ShouldContain($"client_secret={Secret}");
    }

    [Theory]
    [InlineData("ID2052")] // клиента нет в IdPortal
    [InlineData("ID2055")] // секрет не подходит
    public async Task ClientRejected_IsDegradedWithReason(string code)
    {
        var idPortal = new FakeIdPortal(HttpStatusCode.Unauthorized,
            $$"""{"error": "invalid_client", "error_uri": "https://documentation.openiddict.com/errors/{{code}}"}""");

        var entry = await RunConfiguredAsync(idPortal);

        entry.Status.ShouldBe(HealthStatus.Degraded);
        entry.Tags.ShouldNotContain("ready");
        var description = entry.Description.ShouldNotBeNull();
        description.ShouldContain("invalid_client");
        description.ShouldContain(code);
        description.ShouldContain("https://devid.joinrpg.ru/admin/oauthclients/create-resource-server");
        description.ShouldNotContain(Secret);
    }

    [Fact]
    public async Task OtherOAuthError_IsDegradedWithErrorCode()
    {
        // Отказ не про клиента и секрет: советовать «клиент не найден» нельзя.
        var entry = await RunConfiguredAsync(
            new FakeIdPortal(HttpStatusCode.BadRequest, """{"error": "unauthorized_client"}"""));

        entry.Status.ShouldBe(HealthStatus.Degraded);
        entry.Description.ShouldNotBeNull().ShouldContain("unauthorized_client");
        entry.Description.ShouldNotContain("не найден");
    }

    [Theory]
    [InlineData(HttpStatusCode.BadGateway, "<html>Bad gateway</html>")]
    [InlineData(HttpStatusCode.InternalServerError, """{"error": "server_error"}""")]
    [InlineData(HttpStatusCode.OK, "<html>Заглушка</html>")]
    [InlineData(HttpStatusCode.OK, "[]")]
    public async Task UnexpectedAnswer_IsReportedAsUnavailable(HttpStatusCode statusCode, string body)
        => ShouldBeUnavailable(await RunConfiguredAsync(new FakeIdPortal(statusCode, body)));

    [Fact]
    public async Task ConnectionFailure_IsReportedAsUnavailable()
        => ShouldBeUnavailable(await RunConfiguredAsync(new FakeIdPortal(new HttpRequestException("Connection refused"))));

    [Fact]
    public async Task Timeout_IsReportedAsUnavailable()
    {
        // Так HttpClient сообщает о своём таймауте.
        var entry = await RunConfiguredAsync(new FakeIdPortal(new TaskCanceledException("timeout", new TimeoutException())));

        ShouldBeUnavailable(entry);
        // IdPortal может не успеть ответить и из-за отсутствия клиента: он ищет CIMD-документ по его URL.
        entry.Description.ShouldNotBeNull().ShouldContain("отсутствие клиента");
    }

    [Fact]
    public async Task Result_IsCachedAndThenRefreshed()
    {
        var idPortal = new FakeIdPortal(HttpStatusCode.OK, """{"active": false}""");
        var time = new ManualTimeProvider();
        using var provider = BuildProvider(Configured, idPortal, time);
        var healthChecks = provider.GetRequiredService<HealthCheckService>();

        _ = await healthChecks.CheckHealthAsync();
        _ = await healthChecks.CheckHealthAsync();
        idPortal.CallCount.ShouldBe(1);

        time.Now += McpIntrospectionHealthCheck.CacheDuration;
        _ = await healthChecks.CheckHealthAsync();
        idPortal.CallCount.ShouldBe(2);
    }

    [Fact]
    public async Task ClientIdNotEqualToResource_IsReportedAsDegraded()
    {
        // Самая коварная поломка из всех: конфигурация выглядит заполненной, /mcp
        // зарегистрирован, health был Healthy — а IdPortal отвечает 200 {"active": false} на
        // нормальный токен, и наружу это выходит как 401 без объяснений. Ровно так и было на
        // dev: Mcp:ClientId 'dev-joinrpg-ru' при аудитории 'https://dev.joinrpg.ru/mcp'.
        var report = await RunHealthCheckAsync(
            new McpResourceOptions { ClientId = "dev-joinrpg-ru", ClientSecret = "s3cret" });

        var entry = report.Entries[McpRegistration.McpHealthCheckName];
        entry.Status.ShouldBe(HealthStatus.Degraded);
        entry.Description.ShouldNotBeNull().ShouldContain("dev-joinrpg-ru");
        entry.Description.ShouldNotBeNull().ShouldContain("https://dev.joinrpg.ru/mcp");
    }

    private static void ShouldBeUnavailable(HealthReportEntry entry)
    {
        entry.Status.ShouldBe(HealthStatus.Degraded);
        entry.Tags.ShouldNotContain("ready");
        entry.Description.ShouldNotBeNull().ShouldContain("недоступен");
        entry.Description.ShouldNotContain("секрет не подходит");
        entry.Description.ShouldNotContain(Secret);
    }

    private static async Task<HealthReportEntry> RunConfiguredAsync(FakeIdPortal idPortal)
        => (await RunHealthCheckAsync(Configured, idPortal)).Entries[McpRegistration.McpHealthCheckName];

    private static async Task<HealthReport> RunHealthCheckAsync(McpResourceOptions? mcpOptions, FakeIdPortal? idPortal = null)
    {
        using var provider = BuildProvider(mcpOptions, idPortal);
        return await provider.GetRequiredService<HealthCheckService>().CheckHealthAsync();
    }

    private static ServiceProvider BuildProvider(
        McpResourceOptions? mcpOptions, FakeIdPortal? idPortal = null, TimeProvider? timeProvider = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(timeProvider ?? TimeProvider.System);
        services.AddJoinMcp(mcpOptions, HostNames);
        // Без явной заглушки обращение к сети — ошибка теста.
        services.AddHttpClient(McpIntrospectionHealthCheck.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(
                () => idPortal ?? throw new InvalidOperationException("Проверка не должна обращаться к IdPortal"));

        return services.BuildServiceProvider();
    }

    private sealed class ManualTimeProvider : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 24, 0, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class FakeIdPortal : HttpMessageHandler
    {
        private readonly Func<HttpResponseMessage> respond;

        public FakeIdPortal(HttpStatusCode statusCode, string body)
            => respond = () => new HttpResponseMessage(statusCode) { Content = new StringContent(body) };

        public FakeIdPortal(Exception exception) => respond = () => throw exception;

        public int CallCount { get; private set; }

        public Uri? LastUri { get; private set; }

        public string? LastBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            LastUri = request.RequestUri;
            LastBody = await request.Content!.ReadAsStringAsync(cancellationToken);
            return respond();
        }
    }
}
