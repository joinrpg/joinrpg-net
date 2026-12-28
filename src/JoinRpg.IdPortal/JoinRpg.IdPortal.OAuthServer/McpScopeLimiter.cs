using System.Collections.Immutable;
using JoinRpg.IdPortal.OAuthServer.Cimd;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using static OpenIddict.Abstractions.OpenIddictConstants;
using static OpenIddict.Server.OpenIddictServerEvents;

namespace JoinRpg.IdPortal.OAuthServer;

/// <summary>
/// Отбрасывает scope, на которые у MCP-клиента нет права, вместо отказа всему запросу (ADR012 §4).
/// Часть клиентов (Grok) просит всё, что объявлено в метаданных, включая phone и profile, а
/// OpenIddict из-за одного лишнего scope отклоняет вход целиком (ID2051).
/// </summary>
/// <remarks>
/// RFC 6749 §3.3 разрешает выдать меньше запрошенного, если сообщить клиенту фактический scope.
/// Права при этом не расширяются: верхняя граница — по-прежнему <c>Permissions</c> клиента.
/// Обычных OIDC-клиентов это не касается: у них лишний scope означает ошибку настройки, и
/// отказ помогает её заметить.
/// </remarks>
public static class McpScopeLimiter
{
    /// <summary>Из запрошенных scope оставляет те, что клиенту можно выдать.</summary>
    public static async ValueTask<ImmutableArray<string>> LimitToPermittedAsync(
        IOpenIddictApplicationManager manager,
        object application,
        ImmutableArray<string> requestedScopes,
        CancellationToken cancellationToken = default)
    {
        if (!await IsMcpClientAsync(manager, application, cancellationToken))
        {
            return requestedScopes;
        }

        var permissions = await manager.GetPermissionsAsync(application, cancellationToken);
        return [.. requestedScopes.Where(scope =>
            scope switch
            {
                // Права на эти два OpenIddict по scope не проверяет, но offline_access отклоняет,
                // если клиенту не разрешено обновление токена (ID2065).
                Scopes.OpenId => true,
                Scopes.OfflineAccess => permissions.Contains(Permissions.GrantTypes.RefreshToken),
                _ => permissions.Contains(Permissions.Prefixes.Scope + scope),
            })];
    }

    /// <summary>MCP-клиент — это любой CIMD-клиент или заведённый администратором с joinrpg.*.</summary>
    private static async ValueTask<bool> IsMcpClientAsync(
        IOpenIddictApplicationManager manager, object application, CancellationToken cancellationToken)
    {
        if (await CimdApplicationManager.IsCimdOriginAsync(manager, application, cancellationToken))
        {
            return true;
        }

        var permissions = await manager.GetPermissionsAsync(application, cancellationToken);
        return permissions.Any(permission =>
            permission.StartsWith(Permissions.Prefixes.Scope, StringComparison.Ordinal)
            && JoinRpgScopes.IsJoinRpgScope(permission[Permissions.Prefixes.Scope.Length..]));
    }

    internal static void AddMcpScopeLimiter(this OpenIddictServerBuilder options)
    {
        // После ValidateScopes: scope, которого сервер не знает вовсе, по-прежнему ошибка.
        options.AddEventHandler<ValidateAuthorizationRequestContext>(configuration => configuration
            .UseScopedHandler<LimitAuthorizationRequest>()
            .SetOrder(OpenIddictServerHandlers.Authentication.ValidateScopes.Descriptor.Order + 500));

        // Сразу после ValidateAuthentication: дальше идут проверки прав на scope.
        options.AddEventHandler<ValidateTokenRequestContext>(configuration => configuration
            .UseScopedHandler<LimitRefreshRequest>()
            .SetOrder(OpenIddictServerHandlers.Exchange.ValidateAuthentication.Descriptor.Order + 500));

        // До обработчиков ASP.NET Core, которые записывают ответ.
        options.AddEventHandler<ApplyTokenResponseContext>(configuration => configuration
            .UseSingletonHandler<ReportRefreshedScopes>()
            .SetOrder(int.MinValue + 50_000));
    }

    /// <summary>
    /// Урезает scope в самом запросе: его потом читают и встроенные проверки, и connect/authorize.
    /// </summary>
    private static async ValueTask LimitRequestAsync(
        IOpenIddictApplicationManager manager,
        ILogger logger,
        OpenIddictRequest request,
        string? clientId,
        CancellationToken cancellationToken)
    {
        if (clientId is null
            || await manager.FindByClientIdAsync(clientId, cancellationToken) is not { } application)
        {
            return; // Отклонят встроенные проверки.
        }

        var requested = request.GetScopes();
        var permitted = await LimitToPermittedAsync(manager, application, requested, cancellationToken);

        // Не осталось ничего — выдавать нечего, пусть OpenIddict откажет. Пустой scope к тому же
        // значил бы другое: при входе — «только базовые сведения», при обновлении — «всё выданное».
        if (permitted.IsEmpty || permitted.Length == requested.Length)
        {
            return;
        }

        logger.LogInformation(
            "Клиент {ClientId} запросил scope, на которые у него нет права, они отброшены: {DroppedScopes}",
            clientId, string.Join(' ', requested.Except(permitted)));

        request.Scope = string.Join(' ', permitted);
    }

    internal sealed class LimitAuthorizationRequest(
        IOpenIddictApplicationManager applicationManager,
        ILogger<LimitAuthorizationRequest> logger) : IOpenIddictServerHandler<ValidateAuthorizationRequestContext>
    {
        public ValueTask HandleAsync(ValidateAuthorizationRequestContext context)
            => LimitRequestAsync(applicationManager, logger, context.Request, context.ClientId, context.CancellationToken);
    }

    /// <summary>
    /// При обновлении токена клиент может повторить исходный широкий список scope — без урезания
    /// подключение отвалилось бы уже после входа. Право, которое у клиента есть, но согласия на
    /// него не было, не отбрасываем: OpenIddict ответит invalid_grant, и клиент отправит
    /// пользователя на экран согласия.
    /// </summary>
    internal sealed class LimitRefreshRequest(
        IOpenIddictApplicationManager applicationManager,
        ILogger<LimitRefreshRequest> logger) : IOpenIddictServerHandler<ValidateTokenRequestContext>
    {
        public ValueTask HandleAsync(ValidateTokenRequestContext context)
            => context.Request.IsRefreshTokenGrantType()
                ? LimitRequestAsync(applicationManager, logger, context.Request, context.ClientId, context.CancellationToken)
                : default;
    }

    /// <summary>
    /// OpenIddict возвращает scope при обновлении, только если выданное отличается от запроса, а
    /// запрос мы к этому моменту уже урезали. Поэтому сообщаем фактический scope сами.
    /// </summary>
    internal sealed class ReportRefreshedScopes : IOpenIddictServerHandler<ApplyTokenResponseContext>
    {
        public ValueTask HandleAsync(ApplyTokenResponseContext context)
        {
            if (string.IsNullOrEmpty(context.Error)
                && context.Request is { Scope.Length: > 0 } request
                && request.IsRefreshTokenGrantType()
                && string.IsNullOrEmpty(context.Response.Scope))
            {
                context.Response.Scope = request.Scope;
            }

            return default;
        }
    }
}
