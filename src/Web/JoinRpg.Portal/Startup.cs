using System.Globalization;
using Autofac;
using JoinRpg.BlobStorage;
using JoinRpg.Common.BastiliaRatingClient;
using JoinRpg.Common.KogdaIgraClient;
using JoinRpg.Common.Postbox;
using JoinRpg.Common.Telegram;
using JoinRpg.Common.WebComponents;
using JoinRpg.Common.WebInfrastructure;
using JoinRpg.Common.WebInfrastructure.Logging.Filters;
using JoinRpg.Common.WebInfrastructure.S3;
using JoinRpg.Dal.Impl;
using JoinRpg.Dal.Notifications;
using JoinRpg.Domain;
using JoinRpg.Integrations.KogdaIgra;
using JoinRpg.Interfaces;
using JoinRpg.Mcp;
using JoinRpg.Portal.Infrastructure;
using JoinRpg.Portal.Infrastructure.Authentication;
using JoinRpg.Portal.Infrastructure.DiscoverFilters;
using JoinRpg.Portal.Infrastructure.HealthChecks;
using JoinRpg.Portal.Infrastructure.IslandState;
using JoinRpg.Portal.Infrastructure.Jobs;
using JoinRpg.Portal.Infrastructure.Logging;
using JoinRpg.Portal.Infrastructure.Logging.Filters;
using JoinRpg.Portal.Infrastructure.ModelBinding;
using JoinRpg.Portal.Infrastructure.XApi;
using JoinRpg.Services.Advertisement;
using JoinRpg.Services.Export;
using JoinRpg.Services.Impl;
using JoinRpg.Services.Impl.Accommodation;
using JoinRpg.Services.Impl.Characters;
using JoinRpg.Services.Impl.Projects;
using JoinRpg.Services.Interfaces.Notification;
using JoinRpg.Services.Interfaces.Projects;
using JoinRpg.Services.Notifications;
using JoinRpg.Services.Notifications.Senders;
using JoinRpg.Web.Identity.SiteBanners;
using JoinRpg.Web.Identity.Telegram;
using JoinRpg.Web.UriLocators;
using JoinRpg.WebPortal.Managers;
using JoinRpg.WebPortal.Managers.Drp;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace JoinRpg.Portal;

public class Startup(WebApplicationBuilder builder)
{
    private readonly IWebHostEnvironment environment = builder.Environment;

    public IConfiguration Configuration { get; } = builder.Configuration;

    public void ConfigureServices(IJoinServiceCollection services)
    {
        _ = services
            .Configure<S3StorageOptions>(Configuration.GetSection("S3BlobStorage"))
            .Configure<JwtSecretOptions>(Configuration.GetSection("Jwt"))
            .Configure<JwtBearerOptions>(Configuration.GetSection("Jwt"))
            .Configure<NotificationsOptions>(Configuration.GetSection("Notifications"))
            .Configure<JoinRpgHostNamesOptions>(Configuration.GetSection("JoinRpgHostNames"))
            .Configure<TelegramLoginWidgetOptions>(Configuration.GetSection("Telegram"))
            .Configure<TelegramLoginOptions>(Configuration.GetSection("Telegram"))
            .Configure<DrpOptions>(Configuration.GetSection("Drp"))
            .Configure<RoleTimeOptions>(Configuration.GetSection("RoleTime"))
            .Configure<KogdaIgraOptions>(Configuration.GetSection("KogdaIgra"));

        // Глобальный лимитер одновременных анонимных запросов — защита SQL Server от ботнета (#6232)
        _ = services.AddJoinAnonymousRateLimiter(Configuration);

        services.AddOptions<RobotsTxtOptions>()
            .Configure<IOptions<JoinRpgHostNamesOptions>>((robots, hostNames) =>
            {
                robots.MainHost ??= hostNames.Value.MainHost;
                // «$» — конец адреса: сам /mcp закрыт, а список инструментов /mcp/tools открыт.
                robots.DisallowedPaths.AddRange(["/x-api", "/x-game-api", "/webapi", "/swagger", "/openapi", "/mcp$"]);
            });

        services.AddOptionsWithValidateOnStart<BudgetOptions>().BindConfiguration("Budget").ValidateDataAnnotations();
        services.AddOptionsWithValidateOnStart<BudgetMonthlyReportOptions>().BindConfiguration("BudgetMonthlyReport").ValidateDataAnnotations();

        services.AddOptions<BastiliaRatingOptions>().BindConfiguration("BastiliaRating");

        services
            .AddKogdaIgra()
            .AddBastiliaRatingClient()
            ;

        _ = services.AddRouting(options => options.LowercaseUrls = true);
        var mvc = services
            .AddMvc(options =>
            {
                if (!environment.IsEnvironment("IntegrationTest"))
                {
                    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
                }
                options.Filters.Add<RedirectAntiforgeryValidationFailedResultFilter>();
                options.Filters.Add<SerilogMvcFilter>();
                options.Filters.Add<SerilogRazorPagesFilter>();
                options.Filters.Add<SerilogProjectMvcFilter>();
                options.Filters.Add<SerilogProjectRazorPagesFilter>();
                options.Filters.Add(new SetIsProductionFilterAttribute());
                options.Filters.Add(new AddFullUriFilter());
                options.Filters.Add<CurrentProjectAccessResultFilter>();

                options.ModelBinderProviders.Insert(0, new ProjectEntityIdModelBinderProvider());
                options.ModelBinderProviders.Insert(0, new CharacterTypeInfoModelBinderProvider());

                //TODO need to fix this
                options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
            })
            .AddControllersAsServices()
            .AddViewComponentsAsServices();

        services.AddRazorPages(options =>
        {
            options.Conventions.ConfigureFilter(new DiscoverProjectPageFilterAttribute());
            options.Conventions.ConfigureFilter(new SetIsProductionFilterAttribute());
            options.Conventions.ConfigureFilter(new RedirectAntiforgeryValidationFailedResultFilter());
            options.Conventions.ConfigureFilter(new CaptureNoAccessExceptionFilter()); // ловит NoAccessToProject/ProjectDeactivated на Razor Pages (#5983)
        });

        builder.AddJoinWebPlatform("JoinRpg.Portal",
            dataProtectionConnectionStringName: "DataProtection",
            telemetryServiceNames: [
                SenderServiceActivityHolder.ActivitySourceName,
                ProjectPropsServiceActivity.ActivitySourceName,
                CharacterPropsServiceActivity.ActivitySourceName,
                AccommodationPropsServiceActivity.ActivitySourceName,
                NotificationServiceActivity.ActivitySourceName,
                KogdaIgraSyncServiceActivity.ActivitySourceName,
            ]);

        services.AddJoinJobs(Configuration, environment);
        services.AddNotificationsDal(Configuration, environment);

        services.AddJoinDomainServices();


        _ = services.AddJoinAuth(
            Configuration.GetSection("Jwt").Get<JwtSecretOptions>()
                ?? throw new InvalidOperationException("Jwt section is required"),
            environment,
            Configuration.GetSection("Authentication"))
            .AddJoinXApiSwagger();

        var hostNames = Configuration.GetSection("JoinRpgHostNames").Get<JoinRpgHostNamesOptions>()
            ?? throw new InvalidOperationException("JoinRpgHostNames section is required");

        services.AddIdPortalLogin(Configuration.GetSection(IdPortalLoginOptions.SectionName), hostNames);

        services.AddJoinMcp(Configuration.GetSection("Mcp").Get<McpResourceOptions>(), hostNames);

        var healthChecks = services.AddHealthChecks()
            .AddSqlServer(
                Configuration["ConnectionStrings:DefaultConnection"]
                    ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is required"),
                name: "main-sqldb",
                tags: ["ready"],
                timeout: TimeSpan.FromSeconds(5))

            .AddCheck<HealthCheckLoadProjects>("Project load", tags: ["ready"], timeout: TimeSpan.FromSeconds(5));

        _ = services.AddTransient<YandexLogLink>();

        _ = services.AddProblemDetails();
        _ = services.AddExceptionHandler<WebApiExceptionHandler>();
        _ = services.AddSingleton<IAuthorizationMiddlewareResultHandler, XApiAuthorizationResultHandler>();
        _ = services.Configure<ApiBehaviorOptions>(WebApiClientErrorTitles.Configure);

        _ = services.AddUserServicesOnly();

        _ = services
            .AddJoinDal()
            .AddJoinExportService()
            .AddJoinManagers()
            .AddJoinNotificationLayerServices()
            .AddJoinNotificationJobs()
            .AddJoinRpgPostbox(Configuration)
            .AddJoinRpgTelegram(Configuration)
            .AddTransient<TelegramLoginValidator>()
            .AddJoinBlobStorage();

        services.AddJoinAdvertisement();

        _ = services.AddRazorComponents().AddInteractiveWebAssemblyComponents().AddCurrentUserStateServer();
        _ = services.AddJoinRpgWebComponents();
        _ = services.AddJoinSiteBanner();

        // Общий локатор ссылок (ADR032). UriServiceImpl регистрируется в Autofac позже и перекрыл бы
        // эти интерфейсы, поэтому он их не реализует.
        _ = services
            .AddHttpContextAccessor()
            .AddSingleton<IBaseUriProvider, RequestBaseUriProvider>()
            .AddUriLocator();
    }

    /// <summary>
    /// Runs after ConfigureServices
    /// </summary>
    public void ConfigureContainer(ContainerBuilder builder)
    {
        _ = builder
            .RegisterModule(new JoinRpgDomainModule())
            .RegisterModule(new JoinRpgPortalModule());
    }

    // This method gets called by the runtime. Use this method to configure the HTTP request pipeline.
    public void Configure(WebApplication app, IWebHostEnvironment env)
    {

        app.MapStaticAssets().WithoutAcceptRangesForCompressed().ShortCircuit();
        app.UseOpenTelemetryPrometheusScrapingEndpoint();

        _ = app.UseRequestLocalization(options =>
          {
              options.DefaultRequestCulture = new RequestCulture("ru-RU");

              //TODO before adding other cultures, ensure that datetime fields send correct format
              options.SupportedCultures = [new CultureInfo("ru-RU")];
          });

        // Снаружи обработчика исключений: лог запроса видит итоговый код ответа (404 для не найденного
        // проекта — Information), а не исключение, на которое Serilog всегда пишет Error и «responded 500».
        // Стектрейс настоящего сбоя пишет страница ошибки.
        _ = app.UseJoinRequestLogging();

        _ = app.UseExceptionHandler(PortalExceptionHandling.CreateOptions());
        // Re-execute должен стоять прямо на app — иначе не сработает повторный route matching страницы /error/{код}.
        _ = app.UseStatusCodePagesWithReExecute(PortalExceptionHandling.ErrorPagePath + "/{0}");
        // API (/webapi островов Blazor и внешнее x-api / x-game-api) вместо re-execute — ProblemDetails:
        // re-execute отключаем через IStatusCodePagesFeature и пишем тело сами, только если никто
        // его ещё не написал. Иначе острова получили бы HTML-страницу, которую WASM не распарсит.
        _ = app.Use(async (context, next) =>
        {
            var isApi = context.Request.Path.IsApiPath();
            if (isApi && context.Features.Get<IStatusCodePagesFeature>() is { } statusCodePages)
            {
                statusCodePages.Enabled = false;
            }

            await next();

            if (isApi
                && context.Response.StatusCode is >= 400 and < 600
                && !context.Response.HasStarted
                && (!context.Response.Body.CanSeek || context.Response.Body.Length == 0))
            {
                var status = context.Response.StatusCode;
                await context.RequestServices.GetRequiredService<IProblemDetailsService>()
                    .TryWriteAsync(new ProblemDetailsContext
                    {
                        HttpContext = context,
                        ProblemDetails = new ProblemDetails { Status = status, Title = WebApiClientErrorTitles.GetTitle(status) },
                    });
            }
        });

        _ = app.MapOpenApi();
        _ = app.MapSwaggerUI("swagger", c =>
        {
            Swagger.ConfigureUI(c);
            c.RoutePrefix = "swagger";
        });
        _ = app.MapGet("/swagger/ui/index", () => Results.Redirect("/swagger/")); // Cтарая ссылка на сваггер
        // Файл из дистрибутива Swagger UI, странице он не нужен, но ссылается на демонстрационный petstore.
        // ИИ-агенты без JS ищут адрес схемы именно в нём и принимают petstore за наш API.
        _ = app.MapGet("/swagger/swagger-initializer.js", () => Results.Redirect("/swagger/index.js"));

        app.MapJoinHealthChecks();

        _ = app.UseMiddleware<DiscoverProjectMiddleware>();

        _ = app.UseAuthentication();
        _ = app.UseAuthorization()
            // После UseAuthorization: principal из политик (x-api JWT, MCP) появляется только
            // в AuthorizationMiddleware, до него такие запросы лимитировались бы как анонимные (#6232).
            .UseJoinAnonymousRateLimiter()
            .UseMiddleware<CsrfTokenCookieMiddleware>();
        // .NET 11: Blazor static SSR (<AntiforgeryToken /> в компонентах) рендерит токен,
        // только если в пайплайне есть antiforgery-middleware — иначе POST-формы
        // (комментарии, чек-ин в обход и т.п.) уходят без токена и отбиваются в проде.
        // Эндпоинты с [IgnoreAntiforgeryToken] middleware пропускает.
        _ = app.UseAntiforgery();

        // Хостовая страница — дело серверного проекта: ImportMap и Assets живут в
        // Microsoft.AspNetCore.Components.Endpoints, которой в WASM-клиенте нет. Копия в
        // JoinRpg.Blazor.Client отдавала <ImportMap /> в разметку текстом (RZ10012).
        _ = app.MapRazorComponents<Components.App>().AddInteractiveWebAssemblyRenderMode();

        _ = app.MapControllers().WithStaticAssets();
        if (app.Services.GetRequiredService<IOptions<IdPortalLoginOptions>>().Value.IsEnabled)
        {
            app.MapIdPortalLoginForExternalLoginForm();
        }
        else
        {
            app.MapJoinExternalLoginEndpoints("/Account/ExternalLoginCallback");
        }
        app.MapJoinSiteBanner();
        app.MapJoinMcp();
        _ = app.MapAreaControllerRoute("Admin_default", "Admin", "Admin/{controller}/{action=Index}/{id?}");
        _ = app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");
        _ = app.MapRazorPages().WithStaticAssets();
    }
}
