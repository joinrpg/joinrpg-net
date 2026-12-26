using JoinRpg.Common.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace JoinRpg.Common.WebInfrastructure.EfCoreMigration;

/// <summary>
/// Регистрация мигратора EF Core, который накатывает миграции при старте приложения.
/// </summary>
public static class EfCoreMigrationExtensions
{
    /// <summary>
    /// Регистрирует <typeparamref name="TContext"/> и <see cref="IMigratorService"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">Не задана строка подключения <paramref name="connectionStringName"/>.</exception>
    public static void RegisterMigrator<TContext>(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment,
        string connectionStringName,
        Action<DbContextOptionsBuilder>? optionsBuilder = null)
        where TContext : DbContext
    {
        // Без строки подключения DbContext не регистрируется, и мигратор падал бы при запуске
        // невнятной ошибкой DI («Unable to resolve service for type ...DbContext»).
        if (!services.AddJoinEfCoreDbContext<TContext>(configuration, environment, connectionStringName, optionsBuilder))
        {
            throw new InvalidOperationException(
                $"Не задана строка подключения ConnectionStrings:{connectionStringName} для {typeof(TContext).Name}");
        }
        _ = services.AddScoped<IMigratorService, MigrateEfCoreHostService<TContext>>();
    }

    /// <summary>
    /// Зарегистрировать мигратор БД, беря конфигурацию и окружение из <paramref name="builder"/>.
    /// </summary>
    public static void RegisterMigrator<TContext>(
        this WebApplicationBuilder builder,
        string connectionStringName,
        Action<DbContextOptionsBuilder>? optionsBuilder = null)
        where TContext : DbContext
    {
        builder.Services.RegisterMigrator<TContext>(builder.Configuration, builder.Environment, connectionStringName, optionsBuilder);
    }


    /// <summary>
    /// Регистрирует <c>MigrationsLauncher</c> как hosted service.
    /// </summary>
    public static IServiceCollection AddMigrationsLauncher(this IServiceCollection services) => services.AddHostedService<MigrationsLauncher>();
}
