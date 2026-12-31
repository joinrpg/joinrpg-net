using JoinRpg.IdPortal.Client.OAuth;
using JoinRpg.IdPortal.OAuthServer;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace JoinRpg.IdPortal.WebApi;

/// <summary>Перевод имён scope в <see cref="OAuthScopeSet"/> для интерфейса и обратно.</summary>
internal static class OAuthScopeMapper
{
    /// <summary>Scope, которых в наборе нет (например, <c>offline_access</c>), пропускаются.</summary>
    public static OAuthScopeSet ToScopeSet(IReadOnlyCollection<string> scopes) => new()
    {
        OpenId = scopes.Contains(Scopes.OpenId),
        Email = scopes.Contains(Scopes.Email),
        Phone = scopes.Contains(Scopes.Phone),
        Profile = scopes.Contains(Scopes.Profile),
        JoinRpgRead = scopes.Contains(JoinRpgScopes.Read),
        JoinRpgCharactersWrite = scopes.Contains(JoinRpgScopes.CharactersWrite),
        JoinRpgCommentsWrite = scopes.Contains(JoinRpgScopes.CommentsWrite),
        JoinRpgPlotsWrite = scopes.Contains(JoinRpgScopes.PlotsWrite),
    };

    /// <summary>Из прав клиента OpenIddict, где scope записаны с префиксом.</summary>
    public static OAuthScopeSet PermissionsToScopeSet(IEnumerable<string> permissions)
        => ToScopeSet([.. permissions
            .Where(p => p.StartsWith(Permissions.Prefixes.Scope, StringComparison.Ordinal))
            .Select(p => p[Permissions.Prefixes.Scope.Length..])]);

    public static string[] ToScopes(OAuthScopeSet set)
    {
        (bool Included, string Scope)[] scopes =
        [
            (set.OpenId, Scopes.OpenId),
            (set.Email, Scopes.Email),
            (set.Phone, Scopes.Phone),
            (set.Profile, Scopes.Profile),
            (set.JoinRpgRead, JoinRpgScopes.Read),
            (set.JoinRpgCharactersWrite, JoinRpgScopes.CharactersWrite),
            (set.JoinRpgCommentsWrite, JoinRpgScopes.CommentsWrite),
            (set.JoinRpgPlotsWrite, JoinRpgScopes.PlotsWrite),
        ];
        return [.. scopes.Where(s => s.Included).Select(s => s.Scope)];
    }
}
