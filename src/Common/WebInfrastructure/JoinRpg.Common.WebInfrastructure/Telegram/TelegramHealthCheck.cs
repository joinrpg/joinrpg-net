using JoinRpg.Common.Telegram;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace JoinRpg.Common.WebInfrastructure.Telegram;

internal sealed class TelegramHealthCheck(IServiceProvider serviceProvider) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        // Чек зарегистрирован у всех хостов платформы (AddJoinWebPlatform): хосту без AddJoinRpgTelegram
        // Telegram просто не нужен, и /health деградировать не должен.
        if (serviceProvider.GetService<ITelegramServiceFactory>() is not { } telegramServiceFactory)
        {
            return HealthCheckResult.Healthy("Not configured");
        }

        var result = await telegramServiceFactory.GetBotInfo().GetMeAsync(cancellationToken);

        return result switch
        {
            TelegramBotInfoSucceeded succeeded => HealthCheckResult.Healthy("Подключен " + succeeded.BotInfo.Username),
            TelegramBotInfoDisabled => HealthCheckResult.Degraded("Telegram выключен"),
            TelegramBotInfoFailed failed => HealthCheckResult.Unhealthy(
                $"Telegram API вернул ошибку {failed.Error.TelegramErrorCode ?? failed.Error.HttpStatusCode}: {failed.Error.Description}"),
        };
    }
}
