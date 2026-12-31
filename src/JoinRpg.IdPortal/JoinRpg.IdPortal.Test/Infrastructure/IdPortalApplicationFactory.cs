using System.Data.Entity.Infrastructure;
using System.Data.Entity.Migrations;
using AspNet.Security.OAuth.Vkontakte;
using JoinRpg.Dal.Impl;
using JoinRpg.Dal.Impl.Migrations;
using JoinRpg.Data.Write.Interfaces.Notifications;
using JoinRpg.DataModel.Mocks.Fakes;
using JoinRpg.DomainTypes.Notifications;
using JoinRpg.IdPortal.OAuthServer;
using JoinRpg.IdPortal.OAuthServer.Cimd;
using JoinRpg.Interfaces.Notifications;
using JoinRpg.Services.Interfaces.Notification;
using JoinRpg.TestHelpers;
using JoinRpg.TestHelpers.SqlServer;
using JoinRpg.Web.Identity;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using Testcontainers.MsSql;
using Testcontainers.PostgreSql;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace JoinRpg.IdPortal.Test.Infrastructure;

public class IdPortalApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgresContainer = new PostgreSqlBuilder(ProductionPostgres.Image)
        .Build();

    private readonly MsSqlContainer _msSqlContainer = new MsSqlBuilder(ProductionSqlServer.Image).Build();

    /// <summary>Строка подключения к тестовой базе на <see cref="_msSqlContainer"/>, не к его <c>master</c>.</summary>
    private string? _sqlConnectionString;

    public CaptureEmailService CaptureEmail { get; } = new();

    /// <summary>Документы CIMD для тестов — настоящая загрузка по сети отсюда невозможна.</summary>
    public FakeCimdMetadataLoader Cimd { get; } = new();

    /// <summary>Лог входа через соцсеть.</summary>
    public CapturingLogger<ExternalLoginFlowService> ExternalLoginLog { get; } = new();

    /// <summary>Хост Portal. Не совпадает с IdHost, как и на проде: иначе путаница хостов в тестах не видна.</summary>
    public const string MainHost = "portal.example";

    public const string TestClientId = "integration-test-client";
    public const string TestClientSecret = "integration-test-secret";
    public const string TestRedirectUri = "http://localhost/callback";
    public const string TestUserEmail = "test@joinrpg.ru";
    public const string TestUserPassword = "TestPassword123!";
    // First registered user automatically gets the admin role (see MyUserStore.CreateImpl)
    public const string TestAdminEmail = TestUserEmail;
    public const string TestAdminPassword = TestUserPassword;
    public const string TestDisplayName = "Тестовый Пользователь";
    public const string TestResetUserEmail = "reset@joinrpg.ru";
    public const string TestResetUserPassword = "ResetPassword123!";
    public const string TestUnconfirmedUserEmail = "unconfirmed@joinrpg.ru";
    /// <summary>Обычный пользователь: не администратор, пароль ему никто не меняет.</summary>
    public const string TestPlayerEmail = "player@joinrpg.ru";
    public const string TestPlayerPassword = "PlayerPassword123!";

    /// <summary>Проект, в котором тестовый пользователь — мастер: без него на экране согласия не из чего выбирать.</summary>
    public const string TestProjectName = "Проект тестового мастера";
    public int TestProjectId { get; private set; }

    async Task IAsyncLifetime.InitializeAsync()
    {
        Log("Starting containers...");
        await Task.WhenAll(_postgresContainer.StartAsync(), _msSqlContainer.StartAsync());
        Log("Containers started.");

        _sqlConnectionString = await ProductionDatabaseParity.CreateDatabaseAsync(_msSqlContainer, "joinrpg_idportal_test");

        Log("Running EF6 migrations on SQL Server...");
        var migConfig = new Configuration();
        migConfig.TargetDatabase = new DbConnectionInfo(_sqlConnectionString, "System.Data.SqlClient");
        new DbMigrator(migConfig).Update();
        Log("EF6 migrations done.");

        Log("Building web host...");
        _ = Server;
        Log("Web host built.");

        using var scope = Services.CreateScope();

        Log("Running EF Core migrations on PostgreSQL...");
        var db = scope.ServiceProvider.GetRequiredService<IdPortalDbContext>();
        await db.Database.MigrateAsync();
        Log("EF Core migrations done.");

        Log("Creating test users...");
        var userManager = scope.ServiceProvider.GetRequiredService<JoinUserManager>();

        var user = new JoinIdentityUser { UserName = TestUserEmail };
        user.DisplayName = new UserDisplayName(TestDisplayName, null);
        await userManager.CreateAsync(user, TestUserPassword);
        user = await userManager.FindByNameAsync(TestUserEmail)
            ?? throw new InvalidOperationException("Test user not found after creation");
        var token = await userManager.GenerateEmailConfirmationTokenAsync(user);
        await userManager.ConfirmEmailAsync(user, token);

        var resetUser = new JoinIdentityUser { UserName = TestResetUserEmail };
        await userManager.CreateAsync(resetUser, TestResetUserPassword);
        resetUser = await userManager.FindByNameAsync(TestResetUserEmail)
            ?? throw new InvalidOperationException("Reset test user not found after creation");
        token = await userManager.GenerateEmailConfirmationTokenAsync(resetUser);
        await userManager.ConfirmEmailAsync(resetUser, token);

        var player = new JoinIdentityUser { UserName = TestPlayerEmail };
        await userManager.CreateAsync(player, TestPlayerPassword);
        player = await userManager.FindByNameAsync(TestPlayerEmail)
            ?? throw new InvalidOperationException("Player test user not found after creation");
        token = await userManager.GenerateEmailConfirmationTokenAsync(player);
        await userManager.ConfirmEmailAsync(player, token);

        var unconfirmedUser = new JoinIdentityUser { UserName = TestUnconfirmedUserEmail };
        await userManager.CreateAsync(unconfirmedUser, TestUserPassword);

        Log("Test users created.");

        // MyUserStore.CreateImpl only sets IsAdmin=true when there are no users at all,
        // but EF6 seed creates virtual system users first. Promote the test admin explicitly.
        Log("Promoting test admin...");
        var myDb = scope.ServiceProvider.GetRequiredService<MyDbContext>();
        var dbAdmin = myDb.Set<JoinRpg.DataModel.User>().Include("Auth").First(u => u.Email == TestAdminEmail);
        dbAdmin.Auth.IsAdmin = true;
        myDb.SaveChanges();
        Log("Test admin promoted.");

        Log("Creating test project...");
        var project = new JoinRpg.DataModel.Project
        {
            ProjectName = TestProjectName,
            CreatedDate = DateTime.UtcNow,
            Active = true,
            Details = new JoinRpg.DataModel.ProjectDetails { FieldsOrdering = "" },
            ProjectAcls = [new JoinRpg.DataModel.ProjectAcl { UserId = dbAdmin.UserId, IsOwner = true, Role = "Главный мастер" }],
        };
        _ = myDb.Set<JoinRpg.DataModel.Project>().Add(project);
        myDb.SaveChanges();
        TestProjectId = project.ProjectId;
        Log($"Test project created (id {TestProjectId}).");

        Log("Registering OAuth client...");
        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var descriptor = new OpenIddictApplicationDescriptor
        {
            ClientId = TestClientId,
            ClientSecret = TestClientSecret,
            ClientType = ClientTypes.Confidential,
            Permissions =
            {
                Permissions.Endpoints.Authorization,
                Permissions.Endpoints.Token,
                Permissions.GrantTypes.AuthorizationCode,
                Permissions.GrantTypes.RefreshToken,
                Permissions.ResponseTypes.Code,
                Permissions.Prefixes.Scope + Scopes.OpenId,
                Permissions.Prefixes.Scope + Scopes.Email,
                Permissions.Prefixes.Scope + Scopes.Profile,
                Permissions.Prefixes.Scope + Scopes.OfflineAccess,
            },
        };
        descriptor.RedirectUris.Add(new Uri(TestRedirectUri));
        await manager.CreateAsync(descriptor);
        Log("OAuth client registered. InitializeAsync complete.");
    }

    private static void Log(string message) =>
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] [IdPortalFactory] {message}");

    async Task IAsyncLifetime.DisposeAsync()
    {
        await Task.WhenAll(
            _postgresContainer.DisposeAsync().AsTask(),
            _msSqlContainer.DisposeAsync().AsTask());
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        builder.UseSetting("ConnectionStrings:IdPortal", _postgresContainer.GetConnectionString());
        builder.UseSetting("ConnectionStrings:DataProtection", "");
        builder.UseSetting("ConnectionStrings:DailyJob", "");
        builder.UseSetting("ConnectionStrings:Notifications", "");
        builder.UseSetting("ConnectionStrings:DefaultConnection", _sqlConnectionString
            ?? throw new InvalidOperationException("Тестовая база SQL Server ещё не создана"));
        builder.UseSetting("JoinRpgHostNames:IdHost", "localhost");
        builder.UseSetting("JoinRpgHostNames:MainHost", MainHost);
        builder.UseSetting("JoinRpgHostNames:KogdaIgraHost", "localhost");
        builder.UseSetting("JoinRpgHostNames:RatingHost", "localhost");

        // Включает вход через ВК; вместо самого ВК отвечает FakeVkBackchannel
        builder.UseSetting("Authentication:Vkontakte:ClientId", "test-vk-client");
        builder.UseSetting("Authentication:Vkontakte:ClientSecret", "test-vk-secret");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IHostedService>();

            services.RemoveAll<IAccountEmailService<JoinIdentityUser>>();
            services.AddSingleton<IAccountEmailService<JoinIdentityUser>>(CaptureEmail);

            services.RemoveAll<INotificationRepository>();
            services.AddSingleton<INotificationRepository>(FakeNotificationRepository.CreateNullObject());

            services.RemoveAll<INotificationService>();
            services.AddTransient<INotificationService, NullNotificationService>();

            services.AddDataProtection().UseEphemeralDataProtectionProvider();

            services.RemoveAll<ICimdMetadataLoader>();
            services.AddSingleton<ICimdMetadataLoader>(Cimd);

            services.Configure<VkontakteAuthenticationOptions>(VkontakteAuthenticationDefaults.AuthenticationScheme,
                options => options.BackchannelHttpHandler = new FakeVkBackchannel());
            services.AddSingleton<ILogger<ExternalLoginFlowService>>(ExternalLoginLog);

            services.Configure<OpenIddictServerAspNetCoreOptions>(options =>
                options.DisableTransportSecurityRequirement = true);
        });

        _ = builder.UseTestServer();
    }

    private sealed class NullNotificationService : INotificationService
    {
        public Task QueueDirectNotification(NotificationEvent notificationMessage, NotificationChannel directChannel)
            => Task.CompletedTask;

        public Task QueueNotification(NotificationEvent notificationMessage) => Task.CompletedTask;
    }
}
