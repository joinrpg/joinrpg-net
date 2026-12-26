using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace JoinRpg.Common.WebInfrastructure.DataProtection;

/// <summary>
/// Контекст EF Core для хранения ключей ASP.NET Core Data Protection.
/// </summary>
public class DataProtectionDbContext(DbContextOptions<DataProtectionDbContext> options) : DbContext(options), IDataProtectionKeyContext
{
    /// <summary>
    /// Ключи Data Protection.
    /// </summary>
    public DbSet<DataProtectionKey> DataProtectionKeys { get; set; } = null!;
}
