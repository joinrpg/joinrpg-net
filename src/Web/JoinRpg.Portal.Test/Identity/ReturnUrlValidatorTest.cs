using JoinRpg.Common.WebInfrastructure;
using JoinRpg.Web.Identity;

namespace JoinRpg.Portal.Test.Identity;

public class ReturnUrlValidatorTest
{
    private static readonly JoinRpgHostNamesOptions HostNames = new()
    {
        MainHost = "joinrpg.ru",
        IdHost = "id.joinrpg.ru:8443",
        KogdaIgraHost = "kogda-igra.ru",
        RatingHost = "rating.bastilia.ru",
    };

    [Theory]
    [InlineData("/")]
    [InlineData("/game/1")]
    [InlineData("/game/1?x=1&y=2")]
    [InlineData("https://joinrpg.ru/game/1")]
    [InlineData("http://JOINRPG.ru/game/1")]
    [InlineData("https://id.joinrpg.ru:8443/Account/Manage")]
    public void Validate_Allowed_ReturnsSame(string returnUrl)
        => ReturnUrlValidator.Validate(returnUrl, HostNames).ShouldBe(returnUrl);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("//evil.example/")]
    [InlineData("/\\evil.example/")]
    [InlineData("/\t/evil.example/")]
    [InlineData("~/game/1")]
    [InlineData("~//evil.example/")]
    [InlineData("game/1")]
    [InlineData("https://evil.example/")]
    [InlineData("https://joinrpg.ru.evil.example/")]
    [InlineData("https://joinrpg.ru:444/game/1")]
    [InlineData("https://id.joinrpg.ru/Account/Manage")]
    [InlineData("https://user@joinrpg.ru/game/1")]
    [InlineData("javascript:alert(1)")]
    [InlineData("ftp://joinrpg.ru/game/1")]
    [InlineData("https://kogda-igra.ru/")]
    public void Validate_Forbidden_ReturnsNull(string? returnUrl)
        => ReturnUrlValidator.Validate(returnUrl, HostNames).ShouldBeNull();

    [Theory]
    [InlineData("/game/1?x=1", "/game/1?x=1")]
    [InlineData("https://joinrpg.ru/game/1", null)]
    [InlineData("//evil.example/", null)]
    [InlineData("/\t/evil.example/", null)]
    [InlineData("~/game/1", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void GetLocalPath_ReturnsOnlyLocalPath(string? returnUrl, string? expected)
        => ReturnUrlValidator.GetLocalPath(returnUrl).ShouldBe(expected);

    [Fact]
    public void GetMainHostPathAndQuery_MainHost_ReturnsPathAndQuery()
        => ReturnUrlValidator.GetMainHostPathAndQuery("https://joinrpg.ru/game/1?x=1", HostNames).ShouldBe("/game/1?x=1");

    [Theory]
    [InlineData(null)]
    [InlineData("/game/1")]
    [InlineData("https://id.joinrpg.ru:8443/Account/Manage")]
    [InlineData("https://evil.example/game/1")]
    [InlineData("https://joinrpg.ru//evil.example/")]
    [InlineData("https://joinrpg.ru/\\evil.example/")]
    public void GetMainHostPathAndQuery_NotMainHost_ReturnsNull(string? returnUrl)
        => ReturnUrlValidator.GetMainHostPathAndQuery(returnUrl, HostNames).ShouldBeNull();

    [Theory]
    [InlineData("/game/1?x=1", "/game/1?x=1")]
    [InlineData("https://id.joinrpg.ru:8443/Account/Manage?tab=1", "/Account/Manage?tab=1")]
    public void GetIdPortalLocalReturnUrl_LocalOrIdHost_ReturnsLocalPath(string returnUrl, string expected)
        => ReturnUrlValidator.GetIdPortalLocalReturnUrl(returnUrl, HostNames).ShouldBe(expected);

    [Theory]
    [InlineData(null)]
    [InlineData("https://joinrpg.ru/game/1")]
    [InlineData("https://evil.example/game/1")]
    [InlineData("//evil.example/")]
    [InlineData("https://id.joinrpg.ru:8443//evil.example/")]
    [InlineData("https://id.joinrpg.ru:8443/\\evil.example/")]
    public void GetIdPortalLocalReturnUrl_MainHostOrForeign_ReturnsNull(string? returnUrl)
        => ReturnUrlValidator.GetIdPortalLocalReturnUrl(returnUrl, HostNames).ShouldBeNull();

    [Theory]
    [InlineData("https://joinrpg.ru/game/1?x=1", "https://joinrpg.ru/Account/Login?returnUrl=%2Fgame%2F1%3Fx%3D1")]
    [InlineData("/game/1", "Account/Login?returnUrl=%2Fgame%2F1")]
    [InlineData("https://id.joinrpg.ru:8443/Account/Manage", "Account/Login?returnUrl=%2FAccount%2FManage")]
    [InlineData("http://joinrpg.ru/game/1", "https://joinrpg.ru/Account/Login?returnUrl=%2Fgame%2F1")]
    [InlineData("https://evil.example/game/1", "Account/Login")]
    [InlineData("https://joinrpg.ru.evil.example/game/1", "Account/Login")]
    [InlineData("https://joinrpg.ru//evil.example/", "Account/Login")]
    [InlineData(null, "Account/Login")]
    public void BuildLoginLink_ReturnsExpectedLink(string? returnUrl, string expected)
        => ReturnUrlValidator.BuildLoginLink(returnUrl, HostNames).ShouldBe(expected);
}
