using System.Security.Cryptography;
using JoinRpg.Common.WebInfrastructure;
using JoinRpg.IdPortal.OAuthServer.Cimd;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace JoinRpg.IdPortal.OAuthServer;

internal class OAuthClientService(
    IOpenIddictApplicationManager manager,
    IOptions<JoinRpgHostNamesOptions> hostNames) : IOAuthClientService
{
    public async Task<bool> IsClientIdTakenAsync(string clientId, CancellationToken ct = default)
        => await CimdApplicationManager.FindPersistedAsync(manager, clientId, ct) is not null;

    public async Task<string?> CreateClientAsync(
        string clientId,
        string? displayName,
        IReadOnlyList<Uri> redirectUris,
        OAuthClientType clientType,
        IReadOnlyList<string> scopes,
        bool allowRefreshToken,
        IReadOnlyList<Uri>? postLogoutRedirectUris = null,
        CancellationToken ct = default)
    {
        string? secret = null;
        if (clientType == OAuthClientType.Confidential)
        {
            var secretBytes = new byte[32];
            RandomNumberGenerator.Fill(secretBytes);
            secret = Convert.ToBase64String(secretBytes);
        }

        await CreateOrUpdateClientAsync(
            clientId, secret, displayName, redirectUris, clientType, scopes, allowRefreshToken, postLogoutRedirectUris, ct);
        return secret;
    }

    public async Task CreateOrUpdateClientAsync(
        string clientId,
        string? clientSecret,
        string? displayName,
        IReadOnlyList<Uri> redirectUris,
        OAuthClientType clientType,
        IReadOnlyList<string> scopes,
        bool allowRefreshToken,
        IReadOnlyList<Uri>? postLogoutRedirectUris = null,
        CancellationToken ct = default)
    {
        var descriptor = BuildDescriptor(clientId, clientSecret, displayName, redirectUris, clientType, scopes, allowRefreshToken);

        var existing = await CimdApplicationManager.FindPersistedAsync(manager, clientId, ct);
        await SetPostLogoutAsync(descriptor, existing, postLogoutRedirectUris, ct);
        if (existing is null)
        {
            await manager.CreateAsync(descriptor, ct);
        }
        else
        {
            await manager.UpdateAsync(existing, descriptor, ct);
        }
    }

    public async Task<string> CreateResourceServerAsync(
        string clientId,
        string? displayName,
        CancellationToken ct = default)
    {
        var secretBytes = new byte[32];
        RandomNumberGenerator.Fill(secretBytes);
        var secret = Convert.ToBase64String(secretBytes);

        // Ровно одно право — вызывать connect/introspect. Ни authorization code, ни redirect
        // URI, ни scope: resource server сам токенов не получает.
        var descriptor = new OpenIddictApplicationDescriptor
        {
            ClientId = clientId,
            ClientSecret = secret,
            DisplayName = displayName,
            ClientType = ClientTypes.Confidential,
            Permissions = { Permissions.Endpoints.Introspection },
        };

        var existing = await CimdApplicationManager.FindPersistedAsync(manager, clientId, ct);
        if (existing is null)
        {
            await manager.CreateAsync(descriptor, ct);
        }
        else
        {
            await manager.UpdateAsync(existing, descriptor, ct);
        }

        return secret;
    }

    public async Task DeleteClientAsync(string clientId, CancellationToken ct = default)
    {
        var application = await CimdApplicationManager.FindPersistedAsync(manager, clientId, ct)
            ?? throw new InvalidOperationException($"OAuth client with ClientId={clientId} not found.");
        await manager.DeleteAsync(application, ct);
    }

    public async Task<string?> UpdateClientAsync(
        string clientId,
        string? displayName,
        IReadOnlyList<Uri> redirectUris,
        OAuthClientType clientType,
        IReadOnlyList<string> scopes,
        bool allowRefreshToken,
        IReadOnlyList<Uri>? postLogoutRedirectUris = null,
        CancellationToken ct = default)
    {
        var existing = await manager.FindByClientIdAsync(clientId, ct)
            ?? throw new InvalidOperationException($"OAuth client with ClientId={clientId} not found.");

        // Сохранение стёрло бы метку CIMD, и непроверенный клиент сошёл бы за заведённого
        // администратором — то есть входил бы без экрана согласия.
        if (await CimdApplicationManager.IsCimdOriginAsync(manager, existing, ct))
        {
            throw new InvalidOperationException($"OAuth client with ClientId={clientId} is managed by its CIMD document and cannot be edited.");
        }

        string? newSecret = null;
        string? secretForDescriptor = null;

        if (clientType == OAuthClientType.Confidential)
        {
            // Preserve the existing (already-hashed) secret: UpdateAsync only re-hashes when the
            // descriptor's ClientSecret differs from what's currently stored, so feeding it back
            // unchanged leaves the secret untouched instead of wiping it.
            var current = new OpenIddictApplicationDescriptor();
            await manager.PopulateAsync(current, existing, ct);
            secretForDescriptor = current.ClientSecret;

            // The client never had a secret (e.g. it was public before) — it needs one now.
            if (string.IsNullOrEmpty(secretForDescriptor))
            {
                var secretBytes = new byte[32];
                RandomNumberGenerator.Fill(secretBytes);
                newSecret = Convert.ToBase64String(secretBytes);
                secretForDescriptor = newSecret;
            }
        }

        var descriptor = BuildDescriptor(clientId, secretForDescriptor, displayName, redirectUris, clientType, scopes, allowRefreshToken);
        await SetPostLogoutAsync(descriptor, existing, postLogoutRedirectUris, ct);
        await manager.UpdateAsync(existing, descriptor, ct);
        return newSecret;
    }

    /// <summary>
    /// Адреса возврата после выхода и право на <c>connect/endsession</c>. Описание клиента собирается заново, и
    /// сохранение стёрло бы их, поэтому при <paramref name="postLogoutRedirectUris"/> = <c>null</c> переносим прежние (#6380).
    /// </summary>
    private async Task SetPostLogoutAsync(
        OpenIddictApplicationDescriptor descriptor,
        object? existing,
        IReadOnlyList<Uri>? postLogoutRedirectUris,
        CancellationToken ct)
    {
        IEnumerable<Uri> uris = postLogoutRedirectUris ?? [];
        var isAllowed = postLogoutRedirectUris is { Count: > 0 };

        if (postLogoutRedirectUris is null && existing is not null)
        {
            var current = new OpenIddictApplicationDescriptor();
            await manager.PopulateAsync(current, existing, ct);
            uris = current.PostLogoutRedirectUris;
            isAllowed = current.Permissions.Contains(Permissions.Endpoints.EndSession);
        }

        descriptor.PostLogoutRedirectUris.UnionWith(uris);
        if (isAllowed)
        {
            descriptor.Permissions.Add(Permissions.Endpoints.EndSession);
        }
    }

    public async Task<string> RegenerateSecretAsync(string clientId, CancellationToken ct = default)
    {
        var existing = await manager.FindByClientIdAsync(clientId, ct)
            ?? throw new InvalidOperationException($"OAuth client with ClientId={clientId} not found.");

        var clientType = await manager.GetClientTypeAsync(existing, ct);
        if (!string.Equals(clientType, ClientTypes.Confidential, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"OAuth client with ClientId={clientId} is public and has no secret to regenerate.");
        }

        var secretBytes = new byte[32];
        RandomNumberGenerator.Fill(secretBytes);
        var secret = Convert.ToBase64String(secretBytes);

        await manager.UpdateAsync(existing, secret, ct);
        return secret;
    }

    private OpenIddictApplicationDescriptor BuildDescriptor(
        string clientId,
        string? clientSecret,
        string? displayName,
        IReadOnlyList<Uri> redirectUris,
        OAuthClientType clientType,
        IReadOnlyList<string> scopes,
        bool allowRefreshToken)
    {
        // Defense in depth: a joinrpg.* client never gets OIDC scopes, even if the caller made a mistake.
        var isJoinRpgClient = scopes.Any(JoinRpgScopes.IsJoinRpgScope);
        var effectiveScopes = isJoinRpgClient
            ? scopes.Where(JoinRpgScopes.IsJoinRpgScope)
            : scopes;

        var descriptor = new OpenIddictApplicationDescriptor
        {
            ClientId = clientId,
            ClientSecret = clientSecret,
            DisplayName = displayName,
            ClientType = clientType == OAuthClientType.Public ? ClientTypes.Public : ClientTypes.Confidential,
            Permissions =
            {
                Permissions.Endpoints.Authorization,
                Permissions.Endpoints.Token,
                Permissions.GrantTypes.AuthorizationCode,
                Permissions.ResponseTypes.Code,
            }
        };

        if (allowRefreshToken)
        {
            descriptor.Permissions.Add(Permissions.GrantTypes.RefreshToken);
            descriptor.Permissions.Add(Permissions.Prefixes.Scope + Scopes.OfflineAccess);
        }

        foreach (var scope in effectiveScopes)
        {
            descriptor.Permissions.Add(Permissions.Prefixes.Scope + scope);
        }

        if (isJoinRpgClient)
        {
            // MCP-клиент обязан присылать resource (RFC 8707) — спека MCP требует этого
            // безусловно. Без права rsrc: OpenIddict отвечает invalid_target, и флоу
            // обрывается на authorize, не доходя до токена.
            descriptor.Permissions.Add(
                Permissions.Prefixes.Resource + JoinRpgResources.Mcp(hostNames.Value));
        }

        foreach (var uri in redirectUris)
        {
            descriptor.RedirectUris.Add(uri);
        }
        return descriptor;
    }
}
