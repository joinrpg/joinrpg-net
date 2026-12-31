using System.Net;
using HtmlAgilityPack;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Dal.Impl;
using JoinRpg.DataModel;
using JoinRpg.IntegrationTest.TestInfrastructure;
using JoinRpg.Web.Identity;
using Microsoft.AspNetCore.WebUtilities;

namespace JoinRpg.IntegrationTest.Scenarios;

/// <summary>
/// Вход и выход Portal через IdPortal (#6380) на обоих настоящих приложениях. Что <c>connect/endsession</c> не выходит
/// по GET и не принимает чужой адрес возврата, проверяет <c>EndSessionScenario</c> в тестах IdPortal.
/// </summary>
public class PortalSsoScenario(PortalSsoFixture fixture) : IClassFixture<PortalSsoFixture>
{
    private const string Portal = $"https://{PortalSsoFixture.MainHost}";
    private const string IdPortal = $"https://{PortalSsoFixture.IdHost}";
    private const string ProtectedPath = "/manage/changepassword?from=test";
    private const string ProtectedPage = Portal + ProtectedPath;

    private const string LoginForm = "//form[.//input[@name='Input.Email']]";
    private const string OldLoginForm = "//form[.//input[@name='Email']]";
    private const string PortalLogOffForm = "//form[@id='logoutForm']";
    private const string IdPortalLogoutForm = "//form[@id='oauth-logout']";

    private const string PortalSessionCookie = ".AspNetCore.Identity.Application";
    private const string ExternalLoginCookie = "Identity.External";
    private const string CorrelationCookie = ".AspNetCore.Correlation.";

    [Fact]
    public async Task Login_ReturnsToRequestedPageWithPersistentCookie()
    {
        var browser = fixture.CreateBrowser();

        var page = await LoginAsync(browser, await CreateUserAsync(), ProtectedPage);

        ShouldBeAt(page, ProtectedPage);
        var cookies = browser.GetCookies(Portal).ToList();
        cookies.Single(cookie => cookie.Name == PortalSessionCookie).Expires.ShouldBeGreaterThan(DateTime.Now.AddDays(1));
        cookies.ShouldNotContain(cookie => cookie.Name == ExternalLoginCookie);
    }

    [Fact]
    public async Task Login_WithIdPortalSession_AsksNothingAndUpdatesLastLoginDate()
    {
        var (userId, email) = await fixture.CreateUserAsync();
        var browser = fixture.CreateBrowser();
        _ = await LoginAsync(browser, email, ProtectedPage);
        ForgetPortalSession(browser);
        var before = GetLastLoginDate(userId);
        browser.Visited.Clear();

        var page = await browser.OpenAsync(ProtectedPage);

        ShouldBeAt(page, ProtectedPage);
        browser.Visited.ShouldNotContain(uri => uri.Host == PortalSsoFixture.IdHost && uri.AbsolutePath != "/connect/authorize");
        GetLastLoginDate(userId).ShouldNotBeNull().ShouldBeGreaterThan(before.ShouldNotBeNull());
    }

    [Theory]
    [InlineData("https://evil.example/")]
    [InlineData("//evil.example/")]
    [InlineData("/\\evil.example/")]
    [InlineData("~/game/create")]
    public async Task Login_DropsForeignReturnUrl(string returnUrl)
    {
        var page = await LoginAsync(fixture.CreateBrowser(), await CreateUserAsync(), BuildLoginUrl(returnUrl));

        ShouldBeAt(page, Portal + "/");
    }

    /// <summary>Письмо о регистрации открыли через час или в другом браузере.</summary>
    [Fact]
    public async Task LostCorrelationCookie_LoginStartsAgainUnnoticed()
    {
        var browser = fixture.CreateBrowser();
        var loginPage = await browser.OpenAsync(ProtectedPage);
        browser.ForgetCookies(Portal + "/signin-joinrpg", CorrelationCookie);

        var page = await SubmitLoginFormAsync(browser, loginPage, await CreateUserAsync());

        ShouldBeAt(page, ProtectedPage);
        CountCallbacks(browser).ShouldBe(2);
    }

    [Fact]
    public async Task CorrelationCookieAlwaysLost_ShowsErrorInsteadOfLoop()
    {
        var browser = fixture.CreateBrowser();
        browser.BeforeRequest = uri => browser.ForgetCookies(uri.ToString(), CorrelationCookie);

        var page = await LoginAsync(browser, await CreateUserAsync(), ProtectedPage);

        await ShouldBeLoginFailedAsync(page, "проверьте, что в браузере разрешены cookie");
        CountCallbacks(browser).ShouldBe(2);

        // «Попробовать ещё раз» помнит, куда шёл человек
        browser.BeforeRequest = null;
        var retryLink = (await page.AsHtmlDocument()).DocumentNode.SelectNodes("//a[@href]").ShouldNotBeNull()
            .Single(link => WebUtility.HtmlDecode(link.InnerText).Trim() == "Попробовать ещё раз").GetAttributeValue("href", "");
        ShouldBeAt(await browser.OpenAsync(Portal + WebUtility.HtmlDecode(retryLink)), ProtectedPage);
    }

    [Fact]
    public async Task AccountNotAllowedInPortal_ShowsErrorWithLogout()
    {
        var (userId, email) = await fixture.CreateUserAsync();
        var browser = fixture.CreateBrowser();
        _ = await LoginAsync(browser, email, ProtectedPage);
        ForgetPortalSession(browser);
        ChangeUser(userId, user => user.Auth.EmailConfirmed = false);

        var page = await browser.OpenAsync(ProtectedPage);

        await ShouldBeLoginFailedAsync(page, "С этим аккаунтом войти на сайт нельзя");
        browser.GetCookies(Portal).ShouldNotContain(cookie => cookie.Name == PortalSessionCookie);

        // Отсюда можно выйти и войти с другим аккаунтом
        ShouldBeLogoutPage(await browser.SubmitAsync(page, "//form[contains(translate(@action, 'LOF', 'lof'), 'logoff')]"));
    }

    [Theory]
    [InlineData("logout", false)]
    [InlineData("stay", true)]
    public async Task LogOff_UserDecidesAboutIdPortalSession(string decision, bool idPortalSessionSurvives)
    {
        var browser = fixture.CreateBrowser();
        var page = await LoginAsync(browser, await CreateUserAsync(), ProtectedPage);

        var logoutPage = await browser.SubmitAsync(page, PortalLogOffForm);
        ShouldBeLogoutPage(logoutPage);
        GetText(await logoutPage.AsHtmlDocument()).ShouldContain($"Вы вышли с сайта {PortalSsoFixture.MainHost}");
        (await HasPortalSessionAsync(browser)).ShouldBeFalse();

        ShouldBeAt(await browser.SubmitAsync(logoutPage, IdPortalLogoutForm, ("decision", decision)), Portal + "/");

        (await HasPortalSessionAsync(browser)).ShouldBeFalse();
        (await HasIdPortalSessionAsync(browser)).ShouldBe(idPortalSessionSurvives);
    }

    [Fact]
    public async Task LogOff_AfterPortalSessionExpired_StillLeadsToLogoutPage()
    {
        var browser = fixture.CreateBrowser();
        var page = await LoginAsync(browser, await CreateUserAsync(), ProtectedPage);
        ForgetPortalSession(browser);

        ShouldBeLogoutPage(await browser.SubmitAsync(page, PortalLogOffForm));
    }

    [Fact]
    public async Task LogOff_WithoutIdPortalSession_ReturnsAtOnce()
    {
        var browser = fixture.CreateBrowser();
        var page = await LoginAsync(browser, await CreateUserAsync(), ProtectedPage);
        browser.ForgetCookies(IdPortal, "");

        ShouldBeAt(await browser.SubmitAsync(page, PortalLogOffForm), Portal + "/");

        (await HasPortalSessionAsync(browser)).ShouldBeFalse();
    }

    /// <summary>Глобальный фильтр antiforgery здесь включён, как на проде: тесты идут в окружении Development.</summary>
    [Fact]
    public async Task LogOff_WithForgedToken_KeepsPortalSessionAndAsksToConfirm()
    {
        var browser = fixture.CreateBrowser();
        _ = await LoginAsync(browser, await CreateUserAsync(), ProtectedPage);

        var page = await browser.PostAsync(
            Portal + "/account/logoff", new() { [AntiforgeryPostHelpers.FormFieldName] = "forged" });

        ShouldBeAt(page, Portal + "/account/logoff");
        GetText(await page.AsHtmlDocument()).ShouldContain("Вы ещё не вышли с сайта");
        (await HasPortalSessionAsync(browser)).ShouldBeTrue();

        // Форма на странице подтверждения уже с верным токеном
        ShouldBeLogoutPage(await browser.SubmitAsync(page, "//form[@id='confirmLogoutForm']"));
        (await HasPortalSessionAsync(browser)).ShouldBeFalse();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PasswordChange_RevokesSessionsInBothApps(bool changeInPortal)
    {
        var (userId, email) = await fixture.CreateUserAsync();
        var browser = fixture.CreateBrowser();
        _ = await LoginAsync(browser, email, ProtectedPage);

        using (var scope = (changeInPortal ? fixture.Portal.Services : fixture.IdPortalServices).CreateScope())
        {
            var userManager = scope.ServiceProvider.GetRequiredService<JoinUserManager>();
            (await userManager.ChangePasswordAsync(
                await userManager.FindRequiredByIdAsync(userId), PortalSsoFixture.Password, "NewPassword123!")).Succeeded.ShouldBeTrue();
        }
        fixture.StampClock.Advance(TimeSpan.FromSeconds(10));

        // Не просто отозвана сессия Portal: IdPortal тоже просит пароль и не впускает обратно молча
        ShouldBeAt(await browser.OpenAsync(ProtectedPage), IdPortal + "/Account/Login");
    }

    [Fact]
    public async Task WebApi_WithoutSession_Returns401()
    {
        var response = await fixture.CreateBrowser().GetWithoutRedirectsAsync(Portal + "/webapi/1/project/GetContactSettings");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task CookieOfOldLoginForm_WorksAfterSwitch()
    {
        await using var oldPortal = fixture.CreatePortalWithOldLogin();
        var browser = fixture.CreateBrowser();
        browser.Route(PortalSsoFixture.MainHost, oldPortal.Server);
        await LoginWithOldFormAsync(browser, await CreateUserAsync());

        browser.Route(PortalSsoFixture.MainHost, fixture.Portal.Server);

        (await HasPortalSessionAsync(browser)).ShouldBeTrue();
        browser.Visited.ShouldNotContain(uri => uri.Host == PortalSsoFixture.IdHost);
    }

    [Theory]
    [InlineData("/account/login?returnUrl=%2Fgame%2Fcreate", true)]
    [InlineData("/account/login?returnUrl=%2Fgame%2Fcreate", false)]
    [InlineData("/Account/PerformExternalLogin", true)]
    [InlineData("/Account/PerformExternalLogin", false)]
    [InlineData("/account/externalloginconfirmation", true)]
    [InlineData("/account/externalloginconfirmation", false)]
    public async Task OldLoginForms_StartLoginThroughIdPortal(string path, bool isTokenValid)
    {
        await using var oldPortal = fixture.CreatePortalWithOldLogin();
        var browser = fixture.CreateBrowser();
        browser.Route(PortalSsoFixture.MainHost, oldPortal.Server);
        var form = await browser.OpenAsync(Portal + "/account/login");
        var token = await form.GetAntiforgeryTokenAsync("account/login");
        browser.Route(PortalSsoFixture.MainHost, fixture.Portal.Server);
        var email = await CreateUserAsync();

        var page = await browser.PostAsync(Portal + path, new()
        {
            [AntiforgeryPostHelpers.FormFieldName] = isTokenValid ? token : "expired",
            ["Email"] = email,
            ["Password"] = PortalSsoFixture.Password,
            ["provider"] = "Vkontakte",
            ["returnUrl"] = "/game/create",
        });

        ShouldBeAt(page, IdPortal + "/Account/Login");
        browser.GetCookies(Portal).ShouldNotContain(cookie => cookie.Name == PortalSessionCookie);
        ShouldBeAt(await SubmitLoginFormAsync(browser, page, email), Portal + "/game/create");
    }

    /// <summary>Пока вход через IdPortal выключен, формы без верного токена отклоняются, хотя проверка переехала в сами методы.</summary>
    [Theory]
    [InlineData("/account/login")]
    [InlineData("/account/externalloginconfirmation")]
    public async Task OldLoginForms_WithOldLogin_RequireAntiforgeryToken(string path)
    {
        await using var oldPortal = fixture.CreatePortalWithOldLogin();
        var browser = fixture.CreateBrowser();
        browser.Route(PortalSsoFixture.MainHost, oldPortal.Server);

        var page = await browser.PostAsync(Portal + path, new()
        {
            [AntiforgeryPostHelpers.FormFieldName] = "expired",
            ["Email"] = await CreateUserAsync(),
            ["Password"] = PortalSsoFixture.Password,
        });

        ShouldBeAt(page, Portal + "/error/antiforgery");
        browser.GetCookies(Portal).ShouldNotContain(cookie => cookie.Name == PortalSessionCookie);
    }

    /// <summary>Так заканчивается привязка соцсети в профиле, если её state не прочитался.</summary>
    [Fact]
    public async Task ExternalLoginFailed_ShowsErrorInsteadOfLogin()
    {
        var browser = fixture.CreateBrowser();

        var page = await browser.OpenAsync(ExternalLoginRemoteFailure.AddFailedFlag(Portal + "/Account/Login"));

        ShouldBeAt(page, Portal + "/Account/Login");
        var html = await page.AsHtmlDocument();
        GetText(html).ShouldContain("начните привязку заново");
        var profileLink = html.DocumentNode.SelectNodes("//a[@href]").ShouldNotBeNull().Select(link => link.GetAttributeValue("href", ""))
            .First(href => href.EndsWith("/setupprofile", StringComparison.OrdinalIgnoreCase));
        // Страница существует, но требует входа
        ShouldBeAt(await browser.OpenAsync(Portal + profileLink), IdPortal + "/Account/Login");
    }

    [Fact]
    public async Task OldExternalLoginCallback_StartsLoginThroughIdPortal()
        => ShouldBeAt(
            await fixture.CreateBrowser().OpenAsync(Portal + "/account/externallogincallback?returnUrl=%2F"),
            IdPortal + "/Account/Login");

    [Fact]
    public async Task IdPortalUnavailable_LoginShowsErrorAndLogOffStillEndsPortalSession()
    {
        await using var isolatedPortal = fixture.CreatePortalWithoutIdPortal();
        var browser = fixture.CreateBrowser();
        var page = await LoginAsync(browser, await CreateUserAsync(), ProtectedPage);
        browser.Route(PortalSsoFixture.MainHost, isolatedPortal.Server);

        ShouldBeAt(await browser.SubmitAsync(page, PortalLogOffForm), Portal + "/");

        var failed = await browser.OpenAsync(ProtectedPage);
        await ShouldBeLoginFailedAsync(failed, "сейчас недоступен");
        QueryHelpers.ParseQuery(TestBrowser.GetUri(failed).Query)["returnUrl"].ToString().ShouldBe(ProtectedPath, StringCompareShould.IgnoreCase);
    }

    /// <summary>Пока вход через IdPortal выключен, «Выйти» работает как раньше, хотя проверки переехали в сам метод.</summary>
    [Fact]
    public async Task LogOffWithOldLogin_WorksAsBefore()
    {
        await using var oldPortal = fixture.CreatePortalWithOldLogin();
        var browser = fixture.CreateBrowser();
        browser.Route(PortalSsoFixture.MainHost, oldPortal.Server);

        var anonymous = await browser.PostAsync(Portal + "/account/logoff", []);
        ShouldBeAt(anonymous, Portal + "/Account/Login");

        await LoginWithOldFormAsync(browser, await CreateUserAsync());
        var forged = await browser.PostAsync(
            Portal + "/account/logoff", new() { [AntiforgeryPostHelpers.FormFieldName] = "forged" });
        ShouldBeAt(forged, Portal + "/error/antiforgery");
        (await HasPortalSessionAsync(browser)).ShouldBeTrue();

        ShouldBeAt(await browser.SubmitAsync(await browser.OpenAsync(ProtectedPage), PortalLogOffForm), Portal + "/");
        (await HasPortalSessionAsync(browser)).ShouldBeFalse();
        browser.Visited.ShouldNotContain(uri => uri.Host == PortalSsoFixture.IdHost);
    }

    private async Task<string> CreateUserAsync() => (await fixture.CreateUserAsync()).Email;

    /// <summary>Идёт на страницу Portal и вводит пароль в IdPortal.</summary>
    private static async Task<HttpResponseMessage> LoginAsync(TestBrowser browser, string email, string startUrl)
        => await SubmitLoginFormAsync(browser, await browser.OpenAsync(startUrl), email);

    private static Task<HttpResponseMessage> SubmitLoginFormAsync(TestBrowser browser, HttpResponseMessage loginPage, string email)
    {
        ShouldBeAt(loginPage, IdPortal + "/Account/Login");
        return browser.SubmitAsync(loginPage, LoginForm, ("Input.Email", email), ("Input.Password", PortalSsoFixture.Password));
    }

    private static async Task LoginWithOldFormAsync(TestBrowser browser, string email)
    {
        _ = await browser.SubmitAsync(
            await browser.OpenAsync(Portal + "/account/login"), OldLoginForm, ("Email", email), ("Password", PortalSsoFixture.Password));
        (await HasPortalSessionAsync(browser)).ShouldBeTrue();
    }

    private static string BuildLoginUrl(string returnUrl) => QueryHelpers.AddQueryString(Portal + "/Account/Login", "returnUrl", returnUrl);

    private static void ForgetPortalSession(TestBrowser browser) => browser.ForgetCookies(Portal, PortalSessionCookie);

    private static int CountCallbacks(TestBrowser browser)
        => browser.Visited.Count(uri => uri.Host == PortalSsoFixture.MainHost && uri.AbsolutePath == "/signin-joinrpg");

    private static async Task<bool> HasPortalSessionAsync(TestBrowser browser)
        => (await browser.GetWithoutRedirectsAsync(ProtectedPage)).StatusCode == HttpStatusCode.OK;

    /// <summary>Шапка с пользователем есть только у вошедших.</summary>
    private static async Task<bool> HasIdPortalSessionAsync(TestBrowser browser)
        => (await (await browser.OpenAsync(IdPortal + "/")).AsHtmlDocument()).DocumentNode.SelectSingleNode("//div[@class='user-info']") is not null;

    /// <param name="response">Где остановился браузер.</param>
    /// <param name="url">Ожидаемый адрес. Параметры сравниваются, только если они в нём есть.</param>
    private static void ShouldBeAt(HttpResponseMessage response, string url)
    {
        var actual = TestBrowser.GetUri(response);
        (url.Contains('?') ? actual.ToString() : actual.GetLeftPart(UriPartial.Path)).ShouldBe(url, StringCompareShould.IgnoreCase);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static void ShouldBeLogoutPage(HttpResponseMessage response) => ShouldBeAt(response, IdPortal + "/oauth/logout");

    private static async Task ShouldBeLoginFailedAsync(HttpResponseMessage response, string expectedText)
    {
        ShouldBeAt(response, Portal + "/Account/LoginFailed");
        GetText(await response.AsHtmlDocument()).ShouldContain(expectedText);
    }

    private static string GetText(HtmlDocument page) => WebUtility.HtmlDecode(page.DocumentNode.InnerText);

    private DateTimeOffset? GetLastLoginDate(UserIdentification userId)
    {
        DateTimeOffset? date = null;
        ChangeUser(userId, user => date = user.Auth.LastLoginDate);
        return date;
    }

    private void ChangeUser(UserIdentification userId, Action<User> change)
    {
        using var scope = fixture.Portal.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MyDbContext>();
        change(db.Set<User>().Include("Auth").Single(user => user.UserId == userId.Value));
        _ = db.SaveChanges();
    }
}
