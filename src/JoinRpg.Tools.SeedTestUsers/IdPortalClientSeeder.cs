using JoinRpg.Common.WebInfrastructure;
using JoinRpg.IdPortal.OAuthServer;
using JoinRpg.Portal.Infrastructure.Authentication;
using Microsoft.Extensions.Options;

namespace JoinRpg.Tools.SeedTestUsers;

/// <summary>Клиент IdPortal, через которого локальный Portal входит и выходит (#6380).</summary>
internal static class IdPortalClientSeeder
{
    private const string ClientId = "joinrpg-portal";

    /// <summary>Известен всем, поэтому годится только для localhost.</summary>
    private const string ClientSecret = "local-dev-secret";

    /// <summary>Только OAuth-сервер IdPortal с его настройками из исходников. Приложение не запускается.</summary>
    public static WebApplication BuildHost(string contentRoot)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Development,
            ContentRootPath = contentRoot,
        });
        // Остальных сервисов IdPortal здесь нет, поэтому проверять весь контейнер при сборке нельзя
        _ = builder.Host.UseDefaultServiceProvider(options => options.ValidateOnBuild = false);
        _ = builder.Services.Configure<JoinRpgHostNamesOptions>(builder.Configuration.GetSection("JoinRpgHostNames"));
        _ = builder.AddJoinOAuthServer();
        return builder.Build();
    }

    /// <summary>Создаёт клиента или возвращает ему известные секрет и адреса.</summary>
    public static async Task CreatePortalClientAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var mainHost = scope.ServiceProvider.GetRequiredService<IOptions<JoinRpgHostNamesOptions>>().Value.MainHost;

        await scope.ServiceProvider.GetRequiredService<IOAuthClientService>().CreateOrUpdateClientAsync(
            ClientId,
            ClientSecret,
            displayName: mainHost,
            [new Uri($"https://{mainHost}{IdPortalLogin.CallbackPath}")],
            OAuthClientType.Confidential,
            scopes: ["openid"],
            allowRefreshToken: false,
            postLogoutRedirectUris: [new Uri($"https://{mainHost}{IdPortalLogin.SignedOutCallbackPath}")]);

        Console.WriteLine($"Готов клиент IdPortal {ClientId} (секрет {ClientSecret}) для https://{mainHost}");
    }
}
