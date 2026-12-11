using JoinRpg.Common.PrimitiveTypes;
using Microsoft.Extensions.DependencyInjection;

namespace JoinRpg.Web.UriLocators;

public static class UriLocatorRegistration
{
    /// <summary>
    /// Регистрирует <see cref="UriLocator"/> singleton'ом — сам по себе и по всем интерфейсам-локаторам,
    /// которые он реализует (один экземпляр на все); отдельного списка, который можно забыть дополнить, нет.
    /// </summary>
    /// <remarks>
    /// <see cref="IBaseUriProvider"/> регистрирует хост (портал или WASM-клиент), и тоже singleton'ом:
    /// локатор берёт его из корневого контейнера.
    /// </remarks>
    public static IServiceCollection AddUriLocator(this IServiceCollection services)
    {
        _ = services.AddSingleton<UriLocator>();
        foreach (var locatorInterface in LocatorInterfaces)
        {
            _ = services.AddSingleton(locatorInterface, sp => sp.GetRequiredService<UriLocator>());
        }
        return services;
    }

    /// <summary>Интерфейсы-локаторы, которые реализует <see cref="UriLocator"/>.</summary>
    public static IReadOnlyList<Type> LocatorInterfaces { get; } =
        [.. typeof(UriLocator).GetInterfaces().Where(IsUriLocatorInterface)];

    private static bool IsUriLocatorInterface(Type type)
        => (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IUriLocator<>))
            || type.Name.EndsWith("UriLocator", StringComparison.Ordinal);
}
