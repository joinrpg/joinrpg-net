using JoinRpg.Common.Telegram;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace JoinRpg.Common.WebInfrastructure.Telegram;

internal sealed class TelegramHealthCheck(ITelegramServiceFactory telegramServiceFactory) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var result = await telegramServiceFactory.GetBotInfo(null).GetMeAsync(cancellationToken);

        return result switch
        {
            TelegramBotInfoSucceeded succeeded => HealthCheckResult.Healthy("Подключен " + succeeded.BotInfo.Username),
            TelegramBotInfoDisabled => HealthCheckResult.Degraded("Telegram выключен"),
            TelegramBotInfoFailed failed => HealthCheckResult.Unhealthy(
                $"Telegram API вернул ошибку {failed.Error.TelegramErrorCode ?? failed.Error.HttpStatusCode}: {failed.Error.Description}"),
            _ => throw new InvalidOperationException("Unknown Telegram bot info result."),
        };
    }
}
