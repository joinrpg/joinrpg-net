using System.Net;
using HtmlAgilityPack;
using JoinRpg.Web.Identity;
using Microsoft.AspNetCore.Mvc.Testing;

namespace JoinRpg.IdPortal.Test.Scenarios;

/// <summary>
/// returnUrl не теряется, если человек по дороге сбросил пароль, запросил письмо повторно или не смог войти
/// через соцсеть (#6380). Тесты идут по ссылкам со страниц и из писем, как пользователь.
/// </summary>
[Collection("IdPortal")]
public class ReturnUrlScenario(IdPortalApplicationFactory factory)
{
    private const string Password = "ReturnUrlPassword123";

    // Несколько параметров, вложенный URL со своими параметрами и экранированные «+» и кириллица:
    // двойное кодирование или обрыв на & изменили бы строку
    private const string AuthorizeUrl =
        "/connect/authorize?client_id=x&redirect_uri=https%3A%2F%2Fgame.example%2Fcb%3Fa%3D1%26b%3D2&scope=openid%20profile&state=%D0%BF%2B1";

    // https: correlation-cookie внешнего входа помечена Secure
    private static readonly Uri BaseAddress = new("https://localhost");

    [Theory]
    [InlineData(AuthorizeUrl)]
    // Так returnUrl выглядит после connect/authorize
    [InlineData("https://localhost" + AuthorizeUrl)]
    public async Task ResetPassword_LoginReturnsToStart(string returnUrl)
    {
        var email = await CreateUserAsync(confirmed: true);
        var client = CreateClient();
        const string newPassword = "NewReturnUrlPassword123";

        var loginPage = await GetPageAsync(client, LoginUrl(returnUrl));
        _ = await SubmitAsync(client, GetLink(loginPage, "Забыли пароль?"), ("Input.Email", email));

        var resetUrl = new Uri(factory.CaptureEmail.LastResetPasswordUrl.ShouldNotBeNull());
        var reset = await SubmitAsync(client, resetUrl.PathAndQuery,
            ("Input.Email", email), ("Input.Password", newPassword), ("Input.ConfirmPassword", newPassword));

        var confirmation = await GetPageAsync(client, GetLocation(reset));
        var login = await SubmitAsync(client, GetLink(confirmation, "Войдите с новым паролем"),
            ("Input.Email", email), ("Input.Password", newPassword));

        GetLocation(login).ShouldBe(AuthorizeUrl);
    }

    [Theory]
    [InlineData(AuthorizeUrl)]
    [InlineData("https://localhost" + AuthorizeUrl)]
    public async Task ResendEmailConfirmation_LoginReturnsToStart(string returnUrl)
    {
        var email = await CreateUserAsync(confirmed: false);
        var client = CreateClient();

        var loginPage = await GetPageAsync(client, LoginUrl(returnUrl));
        _ = await SubmitAsync(client, GetLink(loginPage, "Не пришло письмо подтверждения?"), ("Input.Email", email));

        var confirmUrl = new Uri(factory.CaptureEmail.GetConfirmEmailUrl(email).ShouldNotBeNull());
        var confirmPage = await GetPageAsync(client, confirmUrl.PathAndQuery);
        var login = await SubmitAsync(client, GetLink(confirmPage, "Нажмите здесь, чтобы войти"),
            ("Input.Email", email), ("Input.Password", Password));

        GetLocation(login).ShouldBe(AuthorizeUrl);
    }

    [Fact]
    public async Task RegisterThenResendFromBrokenLetter_LoginReturnsToStart()
    {
        var email = $"return-url-{Guid.NewGuid():N}@joinrpg.ru";
        var client = CreateClient();

        var loginPage = await GetPageAsync(client, LoginUrl(AuthorizeUrl));
        var register = await SubmitAsync(client, GetLink(loginPage, "Регистрация"),
            ("Input.Email", email), ("Input.Password", Password), ("Input.ConfirmPassword", Password), ("Input.RulesApproved", "true"));

        // Со страницы «проверьте почту» просим письмо ещё раз
        var registered = await GetPageAsync(client, GetLocation(register));
        _ = await SubmitAsync(client, GetLink(registered, "отправьте его ещё раз"), ("Input.Email", email));

        // Ссылка из письма не сработала — просим третье письмо
        var brokenUrl = new Uri(factory.CaptureEmail.GetConfirmEmailUrl(email).ShouldNotBeNull()).PathAndQuery.Replace("code=", "code=broken");
        var failedPage = await GetPageAsync(client, brokenUrl);
        _ = await SubmitAsync(client, GetLink(failedPage, "запросите письмо ещё раз"), ("Input.Email", email));

        var confirmUrl = new Uri(factory.CaptureEmail.GetConfirmEmailUrl(email).ShouldNotBeNull());
        var confirmPage = await GetPageAsync(client, confirmUrl.PathAndQuery);
        var login = await SubmitAsync(client, GetLink(confirmPage, "Нажмите здесь, чтобы войти"),
            ("Input.Email", email), ("Input.Password", Password));

        GetLocation(login).ShouldBe(AuthorizeUrl);
    }

    [Theory]
    [InlineData("error=access_denied", false, LogLevel.Information)] // Отмена на странице ВК
    [InlineData("error=server_error", true, LogLevel.Error)] // Сбой на странице ВК
    [InlineData("code=" + FakeVkBackchannel.TokenThrows, true, LogLevel.Error)]
    [InlineData("code=" + FakeVkBackchannel.TokenUnavailable, true, LogLevel.Error)]
    [InlineData("code=" + FakeVkBackchannel.ProfileUnavailable, true, LogLevel.Error)]
    public async Task ExternalLoginFailure_ReturnsToLoginWithSameReturnUrl(string providerAnswer, bool showsMessage, LogLevel logLevel)
    {
        var client = CreateClient();
        var (callbackPath, state) = await StartExternalLoginAsync(client);

        await ReturnFromVkAsync(client, $"{callbackPath}?{providerAnswer}&state={state}", showsMessage, logLevel);
    }

    /// <summary>
    /// Нет correlation-cookie: вернулись в другом браузере или слишком поздно. ASP.NET отличает этот случай только
    /// текстом ошибки, и тест заметит, если текст изменится.
    /// </summary>
    [Fact]
    public async Task ExternalLoginWithoutCorrelationCookie_IsNotLoggedAsError()
    {
        var (callbackPath, state) = await StartExternalLoginAsync(CreateClient());

        await ReturnFromVkAsync(CreateClient(), $"{callbackPath}?code=xyz&state={state}", showsMessage: true, LogLevel.Information);
    }

    [Theory]
    [InlineData("?code=xyz&state=broken")]
    [InlineData("?code=xyz")]
    public async Task ExternalLoginWithBrokenState_ReturnsToLogin(string query)
    {
        var client = CreateClient();
        var (callbackPath, _) = await StartExternalLoginAsync(client);

        var loginUrl = GetLocation(await client.GetAsync(callbackPath + query));

        new Uri(BaseAddress, loginUrl).AbsolutePath.ShouldBe("/Account/Login");
        ShowsExternalLoginError(await GetPageAsync(client, loginUrl)).ShouldBeTrue();
    }

    /// <summary>Нажимает кнопку ВК на форме входа. Возвращает адрес возврата и state, которые ушли бы в ВК.</summary>
    private static async Task<(string CallbackPath, string State)> StartExternalLoginAsync(HttpClient client)
    {
        var loginPage = await GetPageAsync(client, LoginUrl(AuthorizeUrl));
        var fields = loginPage.GetFormFields("PerformExternalLogin");
        fields.ShouldNotBeEmpty();
        fields["provider"] = "Vkontakte";
        var challenge = await client.PostAsync("/Account/PerformExternalLogin", new FormUrlEncodedContent(fields!));
        challenge.StatusCode.ShouldBe(HttpStatusCode.Found);

        var vkQuery = System.Web.HttpUtility.ParseQueryString(challenge.Headers.Location.ShouldNotBeNull().Query);
        return (new Uri(vkQuery["redirect_uri"].ShouldNotBeNull()).AbsolutePath, Uri.EscapeDataString(vkQuery["state"].ShouldNotBeNull()));
    }

    /// <summary>Возвращается от ВК с неудачей и проверяет, что с формы входа всё ещё можно попасть, куда шли.</summary>
    private async Task ReturnFromVkAsync(HttpClient client, string callbackUrl, bool showsMessage, LogLevel logLevel)
    {
        factory.ExternalLoginLog.Levels.Clear();
        var callback = await client.GetAsync(callbackUrl);
        factory.ExternalLoginLog.Levels.ShouldBe([logLevel]);

        var loginUrl = GetLocation(await client.GetAsync(GetLocation(callback)));
        loginUrl.ShouldStartWith("/Account/Login?");
        ShowsExternalLoginError(await GetPageAsync(client, loginUrl)).ShouldBe(showsMessage);

        var wrongPassword = await SubmitAsync(client, loginUrl,
            ("Input.Email", IdPortalApplicationFactory.TestUserEmail), ("Input.Password", "WrongPassword!"));
        ShowsExternalLoginError(await wrongPassword.AsHtmlDocument()).ShouldBeFalse("после входа по паролю сообщение устарело");

        var login = await SubmitAsync(client, loginUrl,
            ("Input.Email", IdPortalApplicationFactory.TestUserEmail), ("Input.Password", IdPortalApplicationFactory.TestUserPassword));
        GetLocation(login).ShouldBe(AuthorizeUrl);
    }

    private static bool ShowsExternalLoginError(HtmlDocument page)
        => WebUtility.HtmlDecode(page.DocumentNode.InnerText).Contains("Не удалось войти через соцсеть");

    [Theory]
    [InlineData("https://evil.example/")]
    [InlineData("//evil.example/")]
    [InlineData("https://localhost//evil.example/")]
    public async Task ForeignReturnUrl_AfterLogin_GoesToHomePage(string returnUrl)
    {
        var client = CreateClient();

        var login = await SubmitAsync(client, LoginUrl(returnUrl),
            ("Input.Email", IdPortalApplicationFactory.TestUserEmail), ("Input.Password", IdPortalApplicationFactory.TestUserPassword));

        GetLocation(login).ShouldBe("/");
    }

    /// <summary>
    /// У IdPortal есть служебный домен, которого нет в JoinRpgHostNames:IdHost, а connect/authorize присылает
    /// адрес именно того хоста, на который пришли.
    /// </summary>
    [Fact]
    public async Task ReturnUrlOnServiceDomain_AfterLogin_IsKept()
    {
        var serviceDomain = new Uri("https://service.example");
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = serviceDomain });

        var login = await SubmitAsync(client, LoginUrl("https://service.example" + AuthorizeUrl),
            ("Input.Email", IdPortalApplicationFactory.TestUserEmail), ("Input.Password", IdPortalApplicationFactory.TestUserPassword));

        login.StatusCode.ShouldBe(HttpStatusCode.Found);
        new Uri(serviceDomain, login.Headers.Location.ShouldNotBeNull()).AbsoluteUri.ShouldBe("https://service.example" + AuthorizeUrl);
    }

    [Fact]
    public async Task ForeignReturnUrl_IsNotPassedOn()
    {
        const string query = "returnUrl=https%3A%2F%2Fevil.example%2F";
        var confirmedEmail = await CreateUserAsync(confirmed: true);
        var unconfirmedEmail = await CreateUserAsync(confirmed: false);
        var client = CreateClient();

        _ = await SubmitAsync(client, $"/Account/ForgotPassword?{query}", ("Input.Email", confirmedEmail));
        factory.CaptureEmail.LastResetPasswordUrl.ShouldNotBeNull().ShouldNotContain("evil");

        _ = await SubmitAsync(client, $"/Account/ResendEmailConfirmation?{query}", ("Input.Email", unconfirmedEmail));
        factory.CaptureEmail.GetConfirmEmailUrl(unconfirmedEmail).ShouldNotBeNull().ShouldNotContain("evil");

        var confirmation = await GetPageAsync(client, $"/Account/ResetPasswordConfirmation?{query}");
        GetLink(confirmation, "Войдите с новым паролем").ShouldBe("/Account/Login");

        // Прямой заход без внешней cookie — так же выглядит неудачный вход через соцсеть
        var externalLogin = await client.GetAsync($"/Account/ExternalLogin?Action=LoginCallback&{query}");
        GetLocation(externalLogin).ShouldBe("/Account/Login");
    }

    private HttpClient CreateClient()
        => factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = BaseAddress });

    private static string LoginUrl(string returnUrl) => $"/Account/Login?returnUrl={Uri.EscapeDataString(returnUrl)}";

    private async Task<string> CreateUserAsync(bool confirmed)
    {
        var email = $"return-url-{Guid.NewGuid():N}@joinrpg.ru";
        using var scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<JoinUserManager>();
        (await userManager.CreateAsync(new JoinIdentityUser { UserName = email }, Password)).Succeeded.ShouldBeTrue();
        if (confirmed)
        {
            var user = (await userManager.FindByNameAsync(email)).ShouldNotBeNull();
            var token = await userManager.GenerateEmailConfirmationTokenAsync(user);
            (await userManager.ConfirmEmailAsync(user, token)).Succeeded.ShouldBeTrue();
        }
        return email;
    }

    private static async Task<HtmlDocument> GetPageAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, url);
        return await response.AsHtmlDocument();
    }

    /// <summary>Открывает страницу и отправляет её первую форму на тот же адрес, как это делает браузер.</summary>
    private static async Task<HttpResponseMessage> SubmitAsync(HttpClient client, string url, params (string Name, string Value)[] values)
    {
        var doc = await GetPageAsync(client, url);
        var fields = doc.GetFormFields();
        foreach (var (name, value) in values)
        {
            fields.Fill(name, value);
        }
        return await client.PostAsync(WebUtility.HtmlDecode(doc.GetFormAction(url)), new FormUrlEncodedContent(fields!));
    }

    private static string GetLink(HtmlDocument doc, string text)
    {
        var link = doc.DocumentNode.SelectNodes("//a[@href]").ShouldNotBeNull()
            .Where(node => WebUtility.HtmlDecode(node.InnerText).Trim() == text)
            .ShouldHaveSingleItem();
        return ToLocalPath(new Uri(WebUtility.HtmlDecode(link.GetAttributeValue("href", "")), UriKind.RelativeOrAbsolute));
    }

    private static string GetLocation(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Found);
        return ToLocalPath(response.Headers.Location.ShouldNotBeNull());
    }

    private static string ToLocalPath(Uri uri)
    {
        var absolute = new Uri(BaseAddress, uri);
        absolute.Host.ShouldBe(BaseAddress.Host);
        return absolute.PathAndQuery;
    }
}
