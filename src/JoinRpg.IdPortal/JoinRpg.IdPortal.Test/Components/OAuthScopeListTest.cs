using Bunit;
using JoinRpg.IdPortal.Client.OAuth;
using JoinRpg.IdPortal.OAuthServer;
using JoinRpg.IdPortal.WebApi;
using OpenIddict.Abstractions;

namespace JoinRpg.IdPortal.Test.Components;

/// <summary>Список прав общий для экрана согласия (адрес известен) и «Подключённых приложений» (адреса нет).</summary>
public class OAuthScopeListTest : BunitContext
{
    [Theory]
    [InlineData("user@example.com", "Адрес электронной почты: user@example.com")]
    [InlineData(null, "Адрес электронной почты")]
    public void EmailScope_ShowsAddressWhenKnown(string? email, string expected)
        => RenderItems([OpenIddictConstants.Scopes.Email], email).ShouldContain(expected);

    [Fact]
    public void EmailNotRequested_IsNotMentioned()
        => RenderItems([JoinRpgScopes.Read], "user@example.com").ShouldNotContain(item => item.Contains("почты"));

    [Theory]
    [InlineData(JoinRpgScopes.CommentsWrite, true)]
    [InlineData(JoinRpgScopes.Read, false)]
    [InlineData(JoinRpgScopes.CharactersWrite, false)]
    [InlineData(JoinRpgScopes.PlotsWrite, false)]
    public void CommentsWrite_IsListedOnlyWhenRequested(string scope, bool listed)
        => RenderItems([scope], email: null).Any(item => item.Contains("комментариев от вашего имени")).ShouldBe(listed);

    [Theory]
    [InlineData(JoinRpgScopes.PlotsWrite, true)]
    [InlineData(JoinRpgScopes.Read, false)]
    [InlineData(JoinRpgScopes.CharactersWrite, false)]
    [InlineData(JoinRpgScopes.CommentsWrite, false)]
    public void PlotsWrite_IsListedOnlyWhenRequested(string scope, bool listed)
        => RenderItems([scope], email: null).Any(item => item.Contains("Правка сюжетов")).ShouldBe(listed);

    private List<string> RenderItems(string[] scopes, string? email)
        => [.. Render<OAuthScopeList>(p => p.Add(c => c.Scopes, OAuthScopeMapper.ToScopeSet(scopes)).Add(c => c.Email, email).Add(c => c.IsLongTerm, false))
            .FindAll("li").Select(li => li.TextContent.Trim())];
}
