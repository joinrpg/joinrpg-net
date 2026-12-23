using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace JoinRpg.IdPortal.OAuthServer.Cimd;

public static class CimdRegistration
{
    /// <summary>Имя параметра метаданных AS, которым сервер объявляет поддержку CIMD (§5 драфта).</summary>
    public const string SupportedMetadataParameter = "client_id_metadata_document_supported";

    public static IServiceCollection AddCimdSupport(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddMemoryCache();

        services.AddOptions<CimdProxyOptions>()
            .Configure(options => CimdProxyOptions.SelectSection(configuration).Bind(options));

        // Редиректы выключены намеренно у обоих клиентов: следовать за ними — это обход проверки
        // адреса, публичный URL мог бы увести на 127.0.0.1 или в облачную метадату.
        services.AddHttpClient(CimdMetadataLoader.DirectClientName, CimdMetadataLoader.ConfigureHttpClient)
            .ConfigurePrimaryHttpMessageHandler(() => CimdMetadataLoader.CreateHandler());

        services.AddHttpClient(CimdMetadataLoader.ProxyClientName, CimdMetadataLoader.ConfigureHttpClient)
            .ConfigurePrimaryHttpMessageHandler(provider => CimdMetadataLoader.CreateHandler(
                provider.GetRequiredService<IOptions<CimdProxyOptions>>().Value));

        services.AddTransient<ICimdMetadataLoader, CimdMetadataLoader>();

        return services;
    }
}
