using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Data.Write.Interfaces.Notifications;
using JoinRpg.DataModel.Mocks.Fakes;
using JoinRpg.IdPortal.OAuthServer;
using JoinRpg.Portal;
using JoinRpg.Portal.Infrastructure.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Testcontainers.PostgreSql;

namespace JoinRpg.IntegrationTest.TestInfrastructure;

/// <summary>
/// Portal и IdPortal в одном процессе на общей базе пользователей: Portal входит через IdPortal (#6380).
/// Подделана только сеть: запросы Portal к IdPortal идут прямо в его <see cref="TestServer"/>.
/// </summary>
public sealed class PortalSsoFixture : IAsyncLifetime
{
    public const string MainHost = "joinrpg.example";
    public const string IdHost = "id.joinrpg.example";
    public const string Password = "Password123!";

    private const string ClientId = "joinrpg-portal";
    private const string ClientSecret = "integration-test-secret";

    private readonly PostgreSqlContainer postgres = new PostgreSqlBuilder(ProductionPostgres.Image).Build();
    private readonly SsoPortalFactory portal;
    private readonly IdPortalFactory idPortal;

    public PortalSsoFixture()
    {
        portal = new SsoPortalFactory(this);
        idPortal = new IdPortalFactory(this);
    }

    /// <summary>Часы проверки штампа в обоих приложениях: сдвигаем их вместо ожидания.</summary>
    public ShiftedClock StampClock { get; } = new();

    public WebApplicationFactory<Startup> Portal => portal;

    public IServiceProvider IdPortalServices => idPortal.Services;

    /// <summary>Тот же Portal до включения входа через IdPortal: те же ключи и база, поэтому cookie общие.</summary>
    public WebApplicationFactory<Startup> CreatePortalWithOldLogin()
        => portal.WithWebHostBuilder(builder => builder.UseSetting("JoinRpgOidc:ClientId", ""));

    /// <summary>Portal, который не может достучаться до IdPortal и ещё не читал его метаданные.</summary>
    public WebApplicationFactory<Startup> CreatePortalWithoutIdPortal()
        => portal.WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services.Configure<OpenIdConnectOptions>(
            IdPortalLogin.AuthenticationScheme, options => options.BackchannelHttpHandler = new UnavailableHandler())));

    public TestBrowser CreateBrowser()
    {
        var browser = new TestBrowser();
        browser.Route(MainHost, portal.Server);
        browser.Route(IdHost, idPortal.Server);
        return browser;
    }

    public async Task<(UserIdentification UserId, string Email)> CreateUserAsync()
    {
        using var scope = portal.Services.CreateScope();
        return await TestUserProjectHelpers.CreateTestUserWithEmailAsync(scope.ServiceProvider, password: Password);
    }

    async Task IAsyncLifetime.InitializeAsync()
    {
        await Task.WhenAll(postgres.StartAsync(), ((IAsyncLifetime)portal).InitializeAsync());

        using var scope = idPortal.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IdPortalDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<IOAuthClientService>().CreateOrUpdateClientAsync(
            ClientId,
            ClientSecret,
            "joinrpg.ru",
            [new Uri($"https://{MainHost}/signin-joinrpg")],
            OAuthClientType.Confidential,
            ["openid"],
            allowRefreshToken: false,
            postLogoutRedirectUris: [new Uri($"https://{MainHost}/signout-callback-joinrpg")]);
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await portal.DisposeAsync();
        await idPortal.DisposeAsync();
        await postgres.DisposeAsync();
    }

    private static void UseTestHostNames(IWebHostBuilder builder)
    {
        builder.UseSetting("JoinRpgHostNames:MainHost", MainHost);
        builder.UseSetting("JoinRpgHostNames:IdHost", IdHost);
    }

    private sealed class SsoPortalFactory(PortalSsoFixture fixture) : JoinApplicationFactory
    {
        private readonly EphemeralDataProtectionProvider sharedKeys = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);

            UseTestHostNames(builder);
            builder.UseSetting("JoinRpgOidc:ClientId", ClientId);
            builder.UseSetting("JoinRpgOidc:ClientSecret", ClientSecret);
            // Первый запрос к холодному IdPortal на загруженной машине CI может не уложиться в обычный предел
            builder.UseSetting("JoinRpgOidc:MetadataTimeout", "00:01:00");
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IDataProtectionProvider>(sharedKeys);
                services.Configure<SecurityStampValidatorOptions>(options => options.TimeProvider = fixture.StampClock);
                services.Configure<OpenIdConnectOptions>(
                    IdPortalLogin.AuthenticationScheme,
                    options => options.BackchannelHttpHandler = fixture.idPortal.Server.CreateHandler());
            });
        }
    }

    private sealed class IdPortalFactory(PortalSsoFixture fixture) : WebApplicationFactory<global::Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            UseTestHostNames(builder);
            builder.UseSetting("ConnectionStrings:DefaultConnection", fixture.portal.ConnectionString);
            builder.UseSetting("ConnectionStrings:IdPortal", fixture.postgres.GetConnectionString());
            builder.UseSetting("ConnectionStrings:DataProtection", "");
            builder.UseSetting("ConnectionStrings:DailyJob", "");
            builder.UseSetting("ConnectionStrings:Notifications", "");

            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IHostedService>();
                services.RemoveAll<INotificationRepository>();
                services.AddSingleton<INotificationRepository>(FakeNotificationRepository.CreateNullObject());
                services.AddDataProtection().UseEphemeralDataProtectionProvider();
                services.Configure<SecurityStampValidatorOptions>(options => options.TimeProvider = fixture.StampClock);
            });
            builder.ConfigureLogging(logging => logging.SetMinimumLevel(LogLevel.Warning));
            _ = builder.UseTestServer();
        }
    }

    public sealed class ShiftedClock : TimeProvider
    {
        private long shiftTicks;

        public void Advance(TimeSpan shift) => Interlocked.Add(ref shiftTicks, shift.Ticks);

        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + TimeSpan.FromTicks(Interlocked.Read(ref shiftTicks));
    }

    private sealed class UnavailableHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => throw new HttpRequestException("IdPortal недоступен");
    }
}
