using JoinRpg.BlobStorage;
using JoinRpg.Common.WebInfrastructure;
using JoinRpg.Common.WebInfrastructure.S3;
using JoinRpg.Dal.Impl;
using JoinRpg.Dal.JobService;
using JoinRpg.Dal.Notifications;
using JoinRpg.IdPortal.Components.Account;
using JoinRpg.IdPortal.OAuthServer;
using JoinRpg.IdPortal.WebApi;
using JoinRpg.Interfaces;
using JoinRpg.Services.Impl;
using JoinRpg.Services.Notifications;
using JoinRpg.Web.Identity.SiteBanners;
using Microsoft.AspNetCore.Components.Authorization;

namespace JoinRpg.IdPortal;

public static class Startup
{
    public static WebApplicationBuilder ConfigureServices(this WebApplicationBuilder builder)
    {
        // Add services to the container.
        builder.Services.AddRazorComponents()
            .AddInteractiveServerComponents()
            .AddInteractiveWebAssemblyComponents()
            .AddAuthenticationStateSerialization();

        builder.Services.AddCascadingAuthenticationState();
        builder.Services.AddScoped<IdentityUserAccessor>();
        builder.Services.AddScoped<IdentityRedirectManager>();
        builder.Services.AddScoped<AuthenticationStateProvider, IdentityRevalidatingAuthenticationStateProvider>();

        builder.Services.AddJoinDal();

        builder.Services
            .Configure<JoinRpgHostNamesOptions>(builder.Configuration.GetSection("JoinRpgHostNames"))
            .Configure<S3StorageOptions>(builder.Configuration.GetSection("S3BlobStorage"))
            .Configure<NotificationsOptions>(builder.Configuration.GetSection("Notifications"));

        builder.Services.AddOptions<OAuthServerOptions>().BindConfiguration("OAuthServer");

        // Портал аккаунтов — только вход и профиль, в поиске ему делать нечего
        builder.Services.AddOptions<RobotsTxtOptions>().Configure(robots => robots.DisallowAll = true);

        builder.Services.AddJoinExternalLogins(builder.Configuration.GetSection("Authentication"));

        builder.AddJoinWebPlatform("JoinRpg.IdPortal",
                    dataProtectionConnectionStringName: "DataProtection",
                    telemetryServiceNames: []);

        builder.Services.AddUserServicesOnly();

        builder.Services
            .AddJoinIdentity()
            .AddIdPortalWebApi()
            .AddJoinSiteBanner()
            .AddJoinRecaptcha(builder.Configuration)
            .AddJoinAccountRegistration()
            .AddJoinBlobStorage()
            .AddJoinNotificationLayerServices()
            .AddNotificationsDal(builder.Configuration, builder.Environment)
            ;

        // Журнал ежедневных джоб, общий с Portal: по нему джобу за сутки запускает только одна реплика
        builder.Services.AddJobsDal(builder.Configuration, builder.Environment);

        if (builder.Environment.IsDevelopment())
        {
            // На localhost cookie не различают порты: с одинаковыми именами Portal и IdPortal разлогинивали бы друг друга.
            // В остальных окружениях хосты разные, а смена имени разлогинила бы всех.
            _ = builder.Services
                .ConfigureApplicationCookie(options => options.Cookie.Name = "IdPortal.Identity.Application")
                .ConfigureExternalCookie(options => options.Cookie.Name = "IdPortal.Identity.External");
        }

        builder.AddJoinOAuthServer();

        return builder;
    }
}
