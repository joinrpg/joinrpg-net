using System.Data.Common;

namespace JoinRpg.Tools.SeedTestUsers;

/// <summary>Не даёт записать тестовые данные в чужую БД: продовая строка подключения может прийти из переменных среды.</summary>
internal static class LocalDatabaseGuard
{
    /// <summary>Как сервер называется в строках SQL Server и PostgreSQL.</summary>
    private static readonly string[] HostKeys = ["Data Source", "Server", "Address", "Addr", "Network Address", "Host"];

    private static readonly string[] LocalHosts = ["localhost", "127.0.0.1"];

    /// <summary>Локальны ли все заданные строки подключения. <paramref name="requiredName"/> должна быть задана.</summary>
    public static bool AreAllLocal(IConfiguration configuration, string requiredName)
        => configuration.GetSection("ConnectionStrings").GetChildren()
            .Where(connection => !string.IsNullOrWhiteSpace(connection.Value))
            .Select(connection => connection.Key)
            .Union([requiredName], StringComparer.OrdinalIgnoreCase)
            .All(name => IsLocal(configuration, name));

    /// <summary>Если база не локальная, пишет об этом в консоль. Саму строку не показывает: в ней пароль.</summary>
    private static bool IsLocal(IConfiguration configuration, string connectionStringName)
    {
        var hosts = GetHosts(configuration.GetConnectionString(connectionStringName));
        if (hosts.Length > 0 && hosts.All(host => LocalHosts.Contains(host, StringComparer.OrdinalIgnoreCase)))
        {
            return true;
        }

        Console.Error.WriteLine(
            $"Строка подключения {connectionStringName} не похожа на локальную БД (не localhost и не 127.0.0.1), сервер: "
            + (hosts.Length > 0 ? string.Join(", ", hosts) : "не задан"));
        return false;
    }

    private static string[] GetHosts(string? connectionString)
    {
        var builder = new DbConnectionStringBuilder { ConnectionString = connectionString };
        return [.. HostKeys
            .Where(builder.ContainsKey)
            .SelectMany(key => builder[key].ToString()!.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            // В SQL Server после запятой идёт порт, в PostgreSQL — следующий сервер
            .Where(host => !int.TryParse(host, out _))];
    }
}
