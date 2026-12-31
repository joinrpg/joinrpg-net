using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.WebInfrastructure;
using JoinRpg.Web.Identity;
using Microsoft.AspNetCore.WebUtilities;

namespace JoinRpg.Portal.Test.Identity;

public class IdPortalLinksTest
{
    private static readonly JoinRpgHostNamesOptions HostNames = new()
    {
        MainHost = "joinrpg.ru",
        IdHost = "id.joinrpg.ru:8443",
        KogdaIgraHost = "kogda-igra.ru",
        RatingHost = "rating.bastilia.ru",
    };

    [Theory]
    [InlineData("/game/1?x=1&y=2", "https://joinrpg.ru/game/1?x=1&y=2")]
    [InlineData("https://joinrpg.ru/game/1", "https://joinrpg.ru/game/1")]
    [InlineData("https://id.joinrpg.ru:8443/Account/Manage", "https://id.joinrpg.ru:8443/Account/Manage")]
    public void RegisterLink_SafeReturnUrl_PassedAsAbsolute(string returnUrl, string expectedReturnUrl)
    {
        var link = new Uri(IdPortalLinks.BuildRegisterLinkFromMainHost(returnUrl, HostNames));

        link.GetLeftPart(UriPartial.Path).ShouldBe("https://id.joinrpg.ru:8443/Account/Register");
        QueryHelpers.ParseQuery(link.Query)["returnUrl"].ToString().ShouldBe(expectedReturnUrl);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("//evil.example/")]
    [InlineData("https://evil.example/")]
    public void RegisterLink_UnsafeOrMissingReturnUrl_NotPassed(string? returnUrl)
        => IdPortalLinks.BuildRegisterLinkFromMainHost(returnUrl, HostNames)
            .ShouldBe("https://id.joinrpg.ru:8443/Account/Register");

    [Theory]
    [InlineData("/game/1?x=1&y=2", "https://joinrpg.ru/game/1?x=1&y=2")]
    [InlineData("https://evil.example/", null)]
    [InlineData(null, null)]
    public void ResendEmailConfirmationLink_PassesOnlySafeReturnUrl(string? returnUrl, string? expectedReturnUrl)
    {
        var link = new Uri(IdPortalLinks.BuildResendEmailConfirmationLinkFromMainHost(returnUrl, HostNames));

        link.GetLeftPart(UriPartial.Path).ShouldBe("https://id.joinrpg.ru:8443/Account/ResendEmailConfirmation");
        QueryHelpers.ParseQuery(link.Query).GetValueOrDefault("returnUrl").FirstOrDefault().ShouldBe(expectedReturnUrl);
    }

    [Fact]
    public void ConfirmEmailLink_KeepsCodeAfterUrlRoundTrip()
    {
        const string rawCode = "CfDJ8+abc/def==";

        var link = new Uri(IdPortalLinks.BuildConfirmEmailLink(new UserIdentification(42), rawCode, "/game/1", HostNames));

        link.GetLeftPart(UriPartial.Path).ShouldBe("https://id.joinrpg.ru:8443/Account/ConfirmEmail");
        var query = QueryHelpers.ParseQuery(link.Query);
        query["userId"].ToString().ShouldBe("42");
        query["code"].ToString().ShouldBe(rawCode);
        query["returnUrl"].ToString().ShouldBe("/game/1");
    }
}
