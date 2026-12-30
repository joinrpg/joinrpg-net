using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using static OpenIddict.Abstractions.OpenIddictConstants;
using static OpenIddict.Server.OpenIddictServerEvents;

namespace JoinRpg.IdPortal.OAuthServer;

/// <summary>
/// Выдаёт MCP-клиенту refresh-токен, даже если он не запросил <c>offline_access</c> (ADR012 §4).
/// Часть клиентов (Perplexity) просит ровно те scope, что объявляет <c>/mcp</c>, а ресурсу объявлять
/// <c>offline_access</c> спецификация MCP не рекомендует. Без refresh-токена подключение живёт час.
/// </summary>
/// <remarks>
/// Выдавать ли refresh-токен, решает сервер авторизации (RFC 6749 §1.5). Сам scope <c>offline_access</c>
/// не добавляем: клиент получает ровно те права, что просил.
/// </remarks>
public static class McpRefreshTokenIssuer
{
    /// <summary>
    /// Получит ли клиент с такими scope refresh-токен. По этому же правилу экран согласия и
    /// «Подключённые приложения» предупреждают, что доступ долгий.
    /// </summary>
    public static async ValueTask<bool> IsRefreshTokenIssuedAsync(
        IOpenIddictApplicationManager manager,
        object application,
        IReadOnlyCollection<string> scopes,
        CancellationToken cancellationToken = default)
        => scopes.Any(scope => scope == Scopes.OfflineAccess || JoinRpgScopes.IsJoinRpgScope(scope))
            && await manager.HasPermissionAsync(application, Permissions.GrantTypes.RefreshToken, cancellationToken);

    internal static void AddMcpRefreshTokenIssuer(this OpenIddictServerBuilder options)
        // Сразу после EvaluateGeneratedTokens: он решает по одному offline_access, а следующие
        // обработчики уже заводят авторизацию и готовят выбранные токены.
        => options.AddEventHandler<ProcessSignInContext>(configuration => configuration
            .UseScopedHandler<IssueRefreshToken>()
            .SetOrder(OpenIddictServerHandlers.EvaluateGeneratedTokens.Descriptor.Order + 500));

    /// <summary>Срабатывает и при обмене кода, и при обновлении: старый refresh-токен погашается, нужен новый.</summary>
    internal sealed class IssueRefreshToken(IOpenIddictApplicationManager applicationManager)
        : IOpenIddictServerHandler<ProcessSignInContext>
    {
        public async ValueTask HandleAsync(ProcessSignInContext context)
        {
            if (context.EndpointType is not OpenIddictServerEndpointType.Token
                || context.GenerateRefreshToken
                || context.Principal is not { } principal
                || context.ClientId is not { } clientId
                || await applicationManager.FindByClientIdAsync(clientId, context.CancellationToken) is not { } application)
            {
                return;
            }

            if (await IsRefreshTokenIssuedAsync(
                applicationManager, application, principal.GetScopes(), context.CancellationToken))
            {
                context.GenerateRefreshToken = true;
                context.IncludeRefreshToken = true;
            }
        }
    }
}
