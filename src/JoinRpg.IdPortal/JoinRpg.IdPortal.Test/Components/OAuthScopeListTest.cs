using Bunit;
using JoinRpg.IdPortal.Components;
using JoinRpg.IdPortal.OAuthServer;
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

    private List<string> RenderItems(string[] scopes, string? email)
        => [.. Render<OAuthScopeList>(p => p.Add(c => c.Scopes, scopes).Add(c => c.Email, email))
            .FindAll("li").Select(li => li.TextContent.Trim())];
}
