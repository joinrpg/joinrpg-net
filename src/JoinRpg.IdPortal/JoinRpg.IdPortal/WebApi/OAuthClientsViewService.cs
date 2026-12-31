using System.ComponentModel.DataAnnotations;
using JoinRpg.IdPortal.Client.OAuth;
using JoinRpg.IdPortal.Client.OAuthAdmin;
using JoinRpg.IdPortal.OAuthServer;
using JoinRpg.IdPortal.OAuthServer.Cimd;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace JoinRpg.IdPortal.WebApi;

/// <summary>Админка OAuth-клиентов. Права не проверяет: это делают группа эндпоинтов и страницы (<c>JoinAdminAuthorizeView</c>).</summary>
internal class OAuthClientsViewService(
    IOAuthClientService clientService,
    IOpenIddictApplicationManager manager) : IOAuthClientsClient
{
    public async Task<IReadOnlyList<OAuthClientListItem>> GetClientsAsync()
    {
        var list = new List<OAuthClientListItem>();
        await foreach (var application in manager.ListAsync())
        {
            list.Add(new OAuthClientListItem(
                await manager.GetClientIdAsync(application) ?? "",
                await manager.GetDisplayNameAsync(application),
                await manager.GetClientTypeAsync(application),
                await manager.GetPermissionsAsync(application),
                await manager.GetRedirectUrisAsync(application)));
        }
        return list;
    }

    public async Task<OAuthClientDetails> GetClientAsync(string clientId)
    {
        var application = await FindAsync(clientId);
        var permissions = await manager.GetPermissionsAsync(application);

        return new OAuthClientDetails(
            await CimdApplicationManager.IsCimdOriginAsync(manager, application),
            new OAuthClientModel
            {
                ClientId = clientId,
                DisplayName = await manager.GetDisplayNameAsync(application) ?? "",
                RedirectUris = string.Join('\n', await manager.GetRedirectUrisAsync(application)),
                PostLogoutRedirectUris = string.Join('\n', await manager.GetPostLogoutRedirectUrisAsync(application)),
                ClientType = await IsPublicAsync(application) ? OAuthClientTypeChoice.Public : OAuthClientTypeChoice.Confidential,
                Scopes = OAuthScopeMapper.PermissionsToScopeSet(permissions),
                AllowRefreshToken = permissions.Contains(Permissions.GrantTypes.RefreshToken),
            });
    }

    public async Task<string?> CreateAsync(OAuthClientModel client)
    {
        Validate(client);
        var redirectUris = ParseRedirectUris(client.RedirectUris);
        var postLogoutRedirectUris = ParsePostLogoutRedirectUris(client.PostLogoutRedirectUris);
        var scopes = GetScopes(client.Scopes);
        await EnsureClientIdIsFreeAsync(client.ClientId);
        return await clientService.CreateClientAsync(
            client.ClientId, NullIfBlank(client.DisplayName), redirectUris,
            ToClientType(client.ClientType), scopes, client.AllowRefreshToken, postLogoutRedirectUris);
    }

    public async Task<string?> UpdateAsync(OAuthClientModel client)
    {
        Validate(client);
        var application = await FindAsync(client.ClientId);
        if (await CimdApplicationManager.IsCimdOriginAsync(manager, application))
        {
            throw new OAuthClientRefusedException(StatusCodes.Status409Conflict,
                $"Клиент «{client.ClientId}» подключился сам, править его здесь нельзя.");
        }
        return await clientService.UpdateClientAsync(
            client.ClientId, NullIfBlank(client.DisplayName), ParseRedirectUris(client.RedirectUris),
            ToClientType(client.ClientType), GetScopes(client.Scopes), client.AllowRefreshToken,
            ParsePostLogoutRedirectUris(client.PostLogoutRedirectUris));
    }

    public async Task DeleteAsync(string clientId)
    {
        _ = await FindAsync(clientId);
        await clientService.DeleteClientAsync(clientId);
    }

    public async Task<string> RegenerateSecretAsync(string clientId)
    {
        if (await IsPublicAsync(await FindAsync(clientId)))
        {
            throw new OAuthClientRefusedException(StatusCodes.Status409Conflict,
                $"Клиент «{clientId}» публичный, секрета у него нет.");
        }
        return await clientService.RegenerateSecretAsync(clientId);
    }

    public async Task<string> CreateResourceServerAsync(OAuthResourceServerModel resourceServer)
    {
        Validate(resourceServer);
        await EnsureClientIdIsFreeAsync(resourceServer.ClientId);
        return await clientService.CreateResourceServerAsync(resourceServer.ClientId, NullIfBlank(resourceServer.DisplayName));
    }

    /// <summary>
    /// Создание перезаписало бы чужие настройки и секрет, а у CIMD-клиента стёрло бы метку: он стал бы входить без согласия.
    /// </summary>
    private async Task EnsureClientIdIsFreeAsync(string clientId)
    {
        if (await clientService.IsClientIdTakenAsync(clientId))
        {
            throw new OAuthClientRefusedException(StatusCodes.Status409Conflict,
                $"Client ID «{clientId}» уже занят. Изменить клиента или сменить его секрет можно из списка клиентов.");
        }
    }

    private async Task<object> FindAsync(string clientId)
        => (string.IsNullOrEmpty(clientId) ? null : await CimdApplicationManager.FindPersistedAsync(manager, clientId))
            ?? throw new OAuthClientRefusedException(StatusCodes.Status404NotFound, $"Клиент «{clientId}» не найден.");

    private async Task<bool> IsPublicAsync(object application)
        => string.Equals(await manager.GetClientTypeAsync(application), ClientTypes.Public, StringComparison.OrdinalIgnoreCase);

    /// <summary>Те же атрибуты, что проверяет форма: запрос можно прислать и мимо неё.</summary>
    private static void Validate(object model)
    {
        var errors = new List<ValidationResult>();
        if (!Validator.TryValidateObject(model, new ValidationContext(model), errors, validateAllProperties: true))
        {
            throw Refuse(string.Join(" ", errors.Select(e => e.ErrorMessage)));
        }
    }

    private static List<Uri> ParseRedirectUris(string redirectUris)
    {
        var uris = new List<Uri>();
        foreach (var line in SplitLines(redirectUris))
        {
            uris.Add(Uri.TryCreate(line, UriKind.Absolute, out var uri) ? uri : throw Refuse($"Некорректный URI: {line}"));
        }
        return uris.Count > 0 ? uris : throw Refuse("Необходимо указать хотя бы один Redirect URI.");
    }

    /// <returns><c>null</c>, если поля в запросе не было: тогда прежние адреса остаются (#6380).</returns>
    private static List<Uri>? ParsePostLogoutRedirectUris(string? postLogoutRedirectUris)
    {
        if (postLogoutRedirectUris is null)
        {
            return null;
        }

        var uris = new List<Uri>();
        foreach (var line in SplitLines(postLogoutRedirectUris))
        {
            // Адрес с фрагментом OpenIddict не сохранит, а бросит исключение.
            var isValid = Uri.TryCreate(line, UriKind.Absolute, out var uri)
                && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
                && uri.Fragment.Length == 0;
            uris.Add(isValid
                ? uri!
                : throw Refuse($"Некорректный адрес возврата после выхода: {line}. Нужен полный адрес http:// или https:// без «#»."));
        }
        return uris;
    }

    private static string[] SplitLines(string text)
        => text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static string[] GetScopes(OAuthScopeSet set)
    {
        var scopes = OAuthScopeMapper.ToScopes(set);
        if (scopes.Length == 0)
        {
            throw Refuse("Выберите хотя бы один scope.");
        }
        if (set.HasJoinRpgScopes() && !scopes.All(JoinRpgScopes.IsJoinRpgScope))
        {
            throw Refuse("Нельзя одновременно выдавать scope для входа на сайт (OIDC) и scope для доступа к данным проектов (joinrpg.*) — это разные категории клиентов.");
        }
        return scopes;
    }

    private static OAuthClientType ToClientType(OAuthClientTypeChoice choice)
        => choice == OAuthClientTypeChoice.Public ? OAuthClientType.Public : OAuthClientType.Confidential;

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static OAuthClientRefusedException Refuse(string message) => new(StatusCodes.Status400BadRequest, message);
}
