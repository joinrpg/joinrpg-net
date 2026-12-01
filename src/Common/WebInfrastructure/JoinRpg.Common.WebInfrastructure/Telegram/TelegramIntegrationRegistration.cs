using JoinRpg.Common.WebInfrastructure.Telegram;

namespace JoinRpg.Common.WebInfrastructure;

/// <summary>
/// Регистрация ASP.NET Core health check для общей Telegram-интеграции.
/// </summary>
public static class TelegramIntegrationRegistration
{
    /// <summary>
    /// Добавляет проверку «Telegram client» без тега <c>ready</c>.
    /// </summary>
    public static IServiceCollection AddJoinRpgTelegramHealthCheck(this IServiceCollection services)
    {
        _ = services.AddHealthChecks().AddCheck<TelegramHealthCheck>("Telegram client");
        return services;
    }
}
