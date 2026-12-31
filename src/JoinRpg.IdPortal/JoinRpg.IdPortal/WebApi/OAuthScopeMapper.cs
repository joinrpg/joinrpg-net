using JoinRpg.IdPortal.Client.OAuth;
using JoinRpg.IdPortal.OAuthServer;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace JoinRpg.IdPortal.WebApi;

/// <summary>Перевод имён scope в <see cref="OAuthScopeSet"/> для интерфейса.</summary>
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
}
