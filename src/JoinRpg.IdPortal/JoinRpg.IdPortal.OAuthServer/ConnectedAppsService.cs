using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DomainTypes;
using JoinRpg.IdPortal.OAuthServer.Cimd;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace JoinRpg.IdPortal.OAuthServer;

/// <summary>Приложение, которому пользователь выдал согласие (ADR012 §4).</summary>
/// <param name="ApplicationId">Внутренний id приложения в OpenIddict, не <c>client_id</c>.</param>
/// <param name="DisplayName">Название, которое приложение задало себе само.</param>
/// <param name="CimdHost">Домен CIMD-документа; <c>null</c> — клиента завёл администратор.</param>
/// <param name="IsLongTerm">Получает ли приложение refresh-токен, то есть доступ до отзыва.</param>
/// <param name="GrantedAt">Когда выдано последнее согласие; <c>null</c> — раньше дата не сохранялась.</param>
public sealed record ConnectedApp(
    string ApplicationId,
    string DisplayName,
    string? CimdHost,
    IReadOnlyCollection<string> Scopes,
    bool IsLongTerm,
    IReadOnlyCollection<ProjectIdentification> ProjectIds,
    DateTimeOffset? GrantedAt);

/// <summary>Приложения, подключённые пользователем, и отзыв их доступа.</summary>
public interface IConnectedAppsService
{
    /// <summary>
    /// Действующие согласия пользователя, по одной записи на приложение: согласий с разными scope
    /// у него может быть несколько.
    /// </summary>
    Task<IReadOnlyList<ConnectedApp>> GetConnectedAppsAsync(UserIdentification user, CancellationToken ct = default);

    /// <summary>Отзывает у приложения все согласия и токены этого пользователя.</summary>
    Task RevokeAsync(UserIdentification user, string applicationId, CancellationToken ct = default);
}

internal class ConnectedAppsService(
    IOpenIddictApplicationManager applicationManager,
    IOpenIddictAuthorizationManager authorizationManager,
    IOpenIddictTokenManager tokenManager) : IConnectedAppsService
{
    public async Task<IReadOnlyList<ConnectedApp>> GetConnectedAppsAsync(UserIdentification user, CancellationToken ct = default)
    {
        var consents = new List<(string ApplicationId, Consent Consent)>();

        await foreach (var authorization in authorizationManager.FindAsync(
            subject: user.ToString(),
            client: null,
            status: Statuses.Valid,
            type: AuthorizationTypes.Permanent,
            scopes: null,
            cancellationToken: ct))
        {
            if (await authorizationManager.GetApplicationIdAsync(authorization, ct) is { } applicationId)
            {
                consents.Add((applicationId, new Consent(
                    await authorizationManager.GetScopesAsync(authorization, ct),
                    OAuthConsent.ReadGrantedProjects(await authorizationManager.GetPropertiesAsync(authorization, ct)),
                    await authorizationManager.GetCreationDateAsync(authorization, ct))));
            }
        }

        var result = new List<ConnectedApp>();
        foreach (var group in consents.GroupBy(c => c.ApplicationId, c => c.Consent))
        {
            // Именно по id: поиск по client_id у CIMD-клиента скачивает документ, а отозвать доступ
            // нужно и тогда, когда домен приложения недоступен.
            if (await applicationManager.FindByIdAsync(group.Key, ct) is { } application)
            {
                result.Add(await BuildAsync(group.Key, application, [.. group], ct));
            }
        }

        return [.. result.OrderBy(app => app.DisplayName, StringComparer.CurrentCultureIgnoreCase)];
    }

    public async Task RevokeAsync(UserIdentification user, string applicationId, CancellationToken ct = default)
    {
        // Пустой client для OpenIddict означает «без фильтра» — отозвался бы доступ у всех приложений.
        ArgumentException.ThrowIfNullOrWhiteSpace(applicationId);

        var subject = user.ToString();

        // type: null — вместе с согласием отзываются ad-hoc авторизации, которые OpenIddict заводит на
        // каждый вход: токены привязаны к ним, а не к согласию. Авторизации идут первыми: токен, выпущенный
        // параллельным обновлением уже после отзыва токенов, окажется при отозванной авторизации.
        _ = await authorizationManager.RevokeAsync(subject, applicationId, status: null, type: null, ct);
        _ = await tokenManager.RevokeAsync(subject, applicationId, status: null, type: null, ct);
    }

    private async Task<ConnectedApp> BuildAsync(
        string applicationId, object application, IReadOnlyCollection<Consent> consents, CancellationToken ct)
    {
        var clientId = await applicationManager.GetClientIdAsync(application, ct);
        var cimdHost = await CimdApplicationManager.IsCimdOriginAsync(applicationManager, application, ct)
            && CimdClientId.TryParse(clientId, out var cimdClientId)
                ? cimdClientId.Host
                : null;

        string[] scopes = [.. consents.SelectMany(c => c.Scopes).Distinct()];

        return new ConnectedApp(
            applicationId,
            await applicationManager.GetDisplayNameAsync(application, ct) ?? clientId ?? applicationId,
            cimdHost,
            scopes,
            await McpRefreshTokenIssuer.IsRefreshTokenIssuedAsync(applicationManager, application, scopes, ct),
            [.. consents.SelectMany(c => c.ProjectIds).Distinct().Select(id => new ProjectIdentification(id))],
            consents.Max(c => c.GrantedAt));
    }

    private sealed record Consent(
        IReadOnlyCollection<string> Scopes, IReadOnlyCollection<int> ProjectIds, DateTimeOffset? GrantedAt);
}
