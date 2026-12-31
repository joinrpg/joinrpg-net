using System.Net;
using System.Text;
using HtmlAgilityPack;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.WebInfrastructure;
using JoinRpg.Data.Write.Interfaces.Notifications;
using JoinRpg.DataModel.Mocks.Fakes;
using JoinRpg.IntegrationTest.TestInfrastructure;
using JoinRpg.Web.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace JoinRpg.IntegrationTest.Scenarios;

/// <summary>
/// Регистрация и письма подтверждения email переехали в IdPortal (#6378). Portal редиректит на регистрацию
/// и временно подтверждает email по кодам, которые выпустил сам.
/// </summary>
public class RegisterScenario(JoinApplicationFactory factory) : IClassFixture<JoinApplicationFactory>
{
    private const string Password = "Password123!";

    private JoinRpgHostNamesOptions HostNames => factory.Services.GetRequiredService<IOptions<JoinRpgHostNamesOptions>>().Value;

    private string ResendLink => $"https://{HostNames.IdHost}/Account/ResendEmailConfirmation";

    [Fact]
    public async Task RegisterRedirectsToIdPortalWithReturnUrl()
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await client.GetAsync("account/register?returnUrl=%2Fgame%2F1");

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        var location = response.Headers.Location.ShouldNotBeNull();
        location.Authority.ShouldBe(HostNames.IdHost);
        location.AbsolutePath.ShouldBe("/Account/Register");
        QueryHelpers.ParseQuery(location.Query)["returnUrl"].ToString().ShouldBe($"https://{HostNames.MainHost}/game/1");
    }

    [Theory]
    [InlineData("Account/Login?returnUrl=%2Fgame%2F1", HttpStatusCode.OK, "/game/1")]
    [InlineData("Account/Login?returnUrl=https%3A%2F%2Fevil.example%2F", HttpStatusCode.OK, null)]
    [InlineData("no-such-page", HttpStatusCode.NotFound, null)]
    public async Task RegisterLinkInHeaderPassesOnlyMeaningfulReturnUrl(string page, HttpStatusCode expectedStatus, string? expectedPath)
    {
        var response = await factory.CreateClient().GetAsync(page);

        response.StatusCode.ShouldBe(expectedStatus);
        var link = (await response.AsHtmlDocument()).DocumentNode
            .SelectSingleNode("//a[normalize-space(text())='Регистрация']").ShouldNotBeNull();
        var href = new Uri(WebUtility.HtmlDecode(link.GetAttributeValue("href", "")));
        href.GetLeftPart(UriPartial.Path).ShouldBe($"https://{HostNames.IdHost}/Account/Register");
        QueryHelpers.ParseQuery(href.Query).GetValueOrDefault("returnUrl").FirstOrDefault()
            .ShouldBe(expectedPath is null ? null : $"https://{HostNames.MainHost}{expectedPath}");
    }

    /// <summary>
    /// Код выпускает сам Portal, как в письмах, отправленных до выкатки: IdPortal его не расшифрует.
    /// </summary>
    [Fact]
    public async Task ConfirmEmailFromOldLetterConfirmsInPortal()
    {
        var (userId, _) = await CreateUnconfirmedUserAsync();
        var code = await IssueConfirmationCodeAsync(userId);

        var response = await factory.CreateClient().GetAsync($"Account/ConfirmEmail?userId={userId.Value}&code={code}");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.AsHtmlDocument()).GetTitle().ShouldNotBeNull().ShouldStartWith("Подтверждение Email");
        (await IsEmailConfirmedAsync(userId)).ShouldBeTrue();
    }

    [Fact]
    public async Task ConfirmEmailWithBrokenCodeLeadsToResendInIdPortal()
    {
        var (userId, _) = await CreateUnconfirmedUserAsync();

        var response = await factory.CreateClient().GetAsync($"Account/ConfirmEmail?userId={userId.Value}&code=broken");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        GetLinks(await response.AsHtmlDocument()).ShouldContain(ResendLink);
        (await IsEmailConfirmedAsync(userId)).ShouldBeFalse();
    }

    [Theory]
    [InlineData("account/login", null)]
    [InlineData("account/login?returnUrl=%2Fgame%2F1%3Fx%3D1%26y%3D2", "/game/1?x=1&y=2")]
    public async Task LoginOfUnconfirmedUserSendsNoLetterAndLeadsToIdPortal(string loginUrl, string? expectedPath)
    {
        var (userId, email) = await CreateUnconfirmedUserAsync();
        var client = factory.CreateClient();
        var antiforgeryToken = await client.GetAntiforgeryTokenAsync(loginUrl);

        var response = await client.PostFormAsync(loginUrl, antiforgeryToken, ("Email", email), ("Password", Password));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var doc = await response.AsHtmlDocument();
        doc.GetTitle().ShouldNotBeNull().ShouldStartWith("Email не подтвержден");
        var resendLink = GetLinks(doc).Where(link => link.StartsWith(ResendLink)).ShouldHaveSingleItem();
        QueryHelpers.ParseQuery(new Uri(resendLink).Query).GetValueOrDefault("returnUrl").FirstOrDefault()
            .ShouldBe(expectedPath is null ? null : $"https://{HostNames.MainHost}{expectedPath}");

        var notifications = (FakeNotificationRepository)factory.Services.GetRequiredService<INotificationRepository>();
        notifications.InsertedNotifications.ShouldNotContain(n => n.Message.Recipient == userId);
    }

    private async Task<(UserIdentification UserId, string Email)> CreateUnconfirmedUserAsync()
    {
        using var scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<JoinUserManager>();
        var email = $"unconfirmed-{Guid.NewGuid():N}@example.com";

        // Первый пользователь в базе подтверждается автоматически, поэтому перед нужным заводим ещё одного
        _ = await TestUserProjectHelpers.CreateTestUserAsync(scope.ServiceProvider);
        (await userManager.CreateAsync(new JoinIdentityUser { UserName = email }, Password)).Succeeded.ShouldBeTrue();

        var user = (await userManager.FindByNameAsync(email)).ShouldNotBeNull();
        (await userManager.IsEmailConfirmedAsync(user)).ShouldBeFalse();
        return (new UserIdentification(user.Id), email);
    }

    private async Task<string> IssueConfirmationCodeAsync(UserIdentification userId)
    {
        using var scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<JoinUserManager>();
        var token = await userManager.GenerateEmailConfirmationTokenAsync(await userManager.FindRequiredByIdAsync(userId));
        return WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
    }

    private async Task<bool> IsEmailConfirmedAsync(UserIdentification userId)
    {
        using var scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<JoinUserManager>();
        return await userManager.IsEmailConfirmedAsync(await userManager.FindRequiredByIdAsync(userId));
    }

    private static IEnumerable<string> GetLinks(HtmlDocument doc)
        => doc.DocumentNode.SelectNodes("//a[@href]").ShouldNotBeNull().Select(link => WebUtility.HtmlDecode(link.GetAttributeValue("href", "")));
}
