using JoinRpg.IdPortal.Client.OAuth;
using JoinRpg.IdPortal.OAuthServer;
using JoinRpg.IdPortal.WebApi;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace JoinRpg.IdPortal.Test.WebApi;

/// <summary>Scope, забытый в наборе, молча пропал бы и с экрана согласия, и из «Подключённых приложений».</summary>
public class OAuthScopeMapperTest
{
    private static readonly string[] OidcScopes = [Scopes.OpenId, Scopes.Email, Scopes.Phone, Scopes.Profile];

    [Fact]
    public void EveryScope_SetsItsOwnFlag()
    {
        string[] known = [.. JoinRpgScopes.All, .. OidcScopes];

        var flags = known.Select(scope => GetFlags([scope]).ShouldHaveSingleItem()).ToList();

        flags.Distinct().Count().ShouldBe(known.Length);
    }

    /// <summary>Иначе сохранение клиента в админке молча отняло бы у него права.</summary>
    [Fact]
    public void EveryScope_SurvivesRoundTrip()
    {
        string[] known = [.. JoinRpgScopes.All, .. OidcScopes];
        var permissions = known.Select(scope => Permissions.Prefixes.Scope + scope).Append(Permissions.Endpoints.Token);

        OAuthScopeMapper.ToScopes(OAuthScopeMapper.PermissionsToScopeSet(permissions)).ShouldBe(known, ignoreOrder: true);
    }

    [Fact]
    public void OnlyJoinRpgScopes_AreProjectAccess()
    {
        JoinRpgScopes.All.ShouldAllBe(scope => OAuthScopeMapper.ToScopeSet(new[] { scope }).HasJoinRpgScopes());
        OAuthScopeMapper.ToScopeSet(OidcScopes).HasJoinRpgScopes().ShouldBeFalse();
    }

    private static List<string> GetFlags(string[] scopes)
    {
        var set = OAuthScopeMapper.ToScopeSet(scopes);
        return [.. typeof(OAuthScopeSet).GetProperties()
            .Where(p => p.PropertyType == typeof(bool) && (bool)p.GetValue(set)!)
            .Select(p => p.Name)];
    }
}
