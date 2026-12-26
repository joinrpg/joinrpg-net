using JoinRpg.Common.EntityFrameworkCore;
using JoinRpg.Common.WebInfrastructure.DataProtection;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;

namespace JoinRpg.Common.WebInfrastructure;

/// <summary>Регистрация ASP.NET Core Data Protection с хранением ключей в БД.</summary>
public static class DataProtectionRegistration
{
    /// <summary>
    /// Ключи — в отдельной базе <c>DataProtectionDbContext</c> по строке подключения
    /// <paramref name="connectionStringName"/>. Если такой строки подключения нет,
    /// ключи хранятся способом по умолчанию.
    /// </summary>
    public static void AddJoinDataProtection(this IServiceCollection services,
        IConfiguration configuration, IWebHostEnvironment environment, string appName, string connectionStringName)
    {
        var dataProtection = services.AddDataProtection().SetApplicationName(appName);

        if (services.AddJoinEfCoreDbContext<DataProtectionDbContext>(configuration, environment, connectionStringName))
        {
            dataProtection.PersistKeysToDbContext<DataProtectionDbContext>();
        }
    }

    /// <summary>
    /// Хранить ключи в DbContext самого приложения, без отдельной базы для ключей.
    /// Контекст регистрируется отдельно (например, через <see cref="DbContextRegisterHelper.AddJoinEfCoreDbContext{TContext}(Microsoft.Extensions.DependencyInjection.IServiceCollection, Microsoft.Extensions.Configuration.IConfiguration, Microsoft.Extensions.Hosting.IHostEnvironment, string, System.Action{Microsoft.EntityFrameworkCore.DbContextOptionsBuilder})"/>),
    /// таблица ключей появляется в его миграциях.
    /// </summary>
    public static void AddJoinDataProtection<TContext>(this IServiceCollection services, string appName)
        where TContext : DbContext, IDataProtectionKeyContext
        => services.AddDataProtection().SetApplicationName(appName).PersistKeysToDbContext<TContext>();
}
