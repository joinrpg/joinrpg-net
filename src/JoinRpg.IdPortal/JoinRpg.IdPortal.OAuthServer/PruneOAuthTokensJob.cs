using JoinRpg.Common.WebInfrastructure.Job;
using Microsoft.Extensions.Logging;
using OpenIddict.Abstractions;

namespace JoinRpg.IdPortal.OAuthServer;

/// <summary>
/// Удаляет отработавшие коды, токены и авторизации OpenIddict (#6380): сам сервер строки только добавляет.
/// </summary>
/// <remarks>
/// Из записей старше <see cref="MinimumAge"/> OpenIddict удаляет:
/// <list type="bullet">
/// <item>токены — просроченные, погашенные, отозванные и те, чья авторизация отозвана;</item>
/// <item>авторизации без единого токена — отозванные и ad-hoc (их сервер заводит на каждый вход).</item>
/// </list>
/// Действующие согласия (permanent) и действующие refresh-токены вместе с их авторизациями остаются
/// независимо от возраста. Записи без даты создания (так раньше сохранялись согласия) не удаляются никогда,
/// даже отозванные: сравнение с порогом для них не выполняется.
/// </remarks>
internal sealed class PruneOAuthTokensJob(
    IOpenIddictTokenManager tokenManager,
    IOpenIddictAuthorizationManager authorizationManager,
    TimeProvider timeProvider,
    ILogger<PruneOAuthTokensJob> logger) : IJob
{
    /// <summary>
    /// Возраст записи (от создания), раньше которого её не трогаем: срок жизни refresh-токена и сутки запаса.
    /// Меньше нельзя. По погашенному токену сервер распознаёт кражу: если его предъявят повторно, он отзовёт всю
    /// цепочку. Удали мы строку раньше срока, законный клиент, чей токен украли и обновили первым, получил бы просто
    /// invalid_grant, а вор продолжил бы работать. Умолчание OpenIddict.Quartz (14 дней) поэтому не подходит.
    /// </summary>
    internal static readonly TimeSpan MinimumAge = OAuthServerRegistration.RefreshTokenLifetime + TimeSpan.FromDays(1);

    /// <summary>
    /// Предел на весь запуск. <c>PruneAsync</c> удаляет пачками, до тысячи проходов, и ошибку прохода не пробрасывает,
    /// а копит до конца. Если база отвечает таймаутами, без предела джоба крутилась бы часами и нагружала её.
    /// </summary>
    internal static readonly TimeSpan TimeLimit = TimeSpan.FromMinutes(15);

    public async Task RunOnce(CancellationToken cancellationToken)
    {
        using var timeout = new CancellationTokenSource(TimeLimit, timeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);

        try
        {
            await PruneAsync(linked.Token);
        }
        catch (OperationCanceledException ex) when (timeout.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            // Планировщик запишет запуск как Error и выведет это сообщение в лог.
            throw new TimeoutException(
                $"Очистка токенов OAuth не уложилась в {TimeLimit.TotalMinutes} минут и прервана. Остаток доделает следующий запуск.",
                ex);
        }
    }

    private async Task PruneAsync(CancellationToken cancellationToken)
    {
        var threshold = timeProvider.GetUtcNow() - MinimumAge;

        // Порядок важен: авторизация удаляется, только когда у неё не осталось токенов.
        var tokens = await tokenManager.PruneAsync(threshold, cancellationToken);
        logger.LogInformation("Удалено токенов OAuth, созданных до {threshold}: {tokenCount}", threshold, tokens);

        var authorizations = await authorizationManager.PruneAsync(threshold, cancellationToken);
        logger.LogInformation("Удалено авторизаций OAuth, созданных до {threshold}: {authorizationCount}", threshold, authorizations);
    }
}
