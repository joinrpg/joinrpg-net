using System.Net;
using HtmlAgilityPack;
using Microsoft.AspNetCore.Mvc.Testing;

namespace JoinRpg.IdPortal.Test.Scenarios;

/// <summary>
/// Регистрация по email/паролю в IdPortal (#6378): форма, письмо подтверждения, подтверждение и вход.
/// </summary>
[Collection("IdPortal")]
public class RegisterScenario(IdPortalApplicationFactory factory)
{
    private const string Password = "RegisterPassword123";

    // В тестовой фабрике MainHost и IdHost — оба localhost
    private const string MainHostReturnUrl = "https://localhost/game/1";

    [Theory]
    [InlineData("/Account/Register")]
    [InlineData("/Account/RegisterConfirmation")]
    [InlineData("/Account/ResendEmailConfirmation")]
    [InlineData("/Account/ConfirmEmail")]
    [InlineData("/Account/ConfirmEmail?userId=abc&code=xyz")]
    [InlineData("/Account/ConfirmEmail?userId=999999&code=xyz")]
    public async Task AccountPage_Get_ReturnsOk(string url)
    {
        var client = CreateClient();

        var response = await client.GetAsync(url);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task RegisterPage_HasAllFields()
    {
        var client = CreateClient();

        // Форма регистрации — первая на странице, вторая (соцсети) идёт после неё
        var doc = await (await client.GetAsync("/Account/Register")).AsHtmlDocument();
        var fields = doc.GetFormFields();

        fields.Keys.ShouldContain("Input.Email");
        fields.Keys.ShouldContain("Input.Password");
        fields.Keys.ShouldContain("Input.ConfirmPassword");
        fields.Keys.ShouldContain("Input.RulesApproved");
    }

    [Fact]
    public async Task LoginPage_RegisterLink_KeepsReturnUrlAndSkipsEnhancedNavigation()
    {
        var client = CreateClient();

        var doc = await (await client.GetAsync("/Account/Login?returnUrl=%2Fconnect%2Fauthorize%3Fx%3D1")).AsHtmlDocument();
        var link = doc.DocumentNode.SelectSingleNode("//a[normalize-space(text())='Регистрация']").ShouldNotBeNull();

        WebUtility.HtmlDecode(link.GetAttributeValue("href", ""))
            .ShouldBe("Account/Register?returnUrl=%2Fconnect%2Fauthorize%3Fx%3D1");
        // Иначе enhanced navigation не выполнит скрипт reCAPTCHA на странице регистрации
        link.GetAttributeValue("data-enhance-nav", "").ShouldBe("false");
    }

    [Fact]
    public async Task Register_NewEmail_RequiresConfirmationBeforeLogin()
    {
        var email = NewEmail();
        var client = CreateClient();

        var response = await PostRegisterAsync(client, email, rulesApproved: true);

        response.StatusCode.ShouldBe(HttpStatusCode.Found);
        response.Headers.Location!.ToString().ShouldContain("Account/RegisterConfirmation");

        var confirmUrl = factory.CaptureEmail.GetConfirmEmailUrl(email);
        confirmUrl.ShouldNotBeNull();
        confirmUrl.ShouldNotContain("&amp;");
        new Uri(confirmUrl).AbsolutePath.ShouldBe("/Account/ConfirmEmail");

        (await TryLoginAsync(email)).ShouldBeFalse("до подтверждения email войти нельзя");

        var confirmPage = await client.GetAsync(new Uri(confirmUrl).PathAndQuery);
        confirmPage.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await confirmPage.Content.ReadAsStringAsync()).ShouldContain("Спасибо, что подтвердили свой email");

        (await TryLoginAsync(email)).ShouldBeTrue();
    }

    [Fact]
    public async Task ConfirmEmail_BrokenCode_ShowsFailure()
    {
        var email = NewEmail();
        var client = CreateClient();
        _ = await PostRegisterAsync(client, email, rulesApproved: true);
        var confirmPath = new Uri(factory.CaptureEmail.GetConfirmEmailUrl(email).ShouldNotBeNull()).PathAndQuery;

        var response = await client.GetAsync(confirmPath.Replace("code=", "code=broken"));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldContain("Не удалось подтвердить Email");
        (await TryLoginAsync(email)).ShouldBeFalse();
    }

    [Fact]
    public async Task Register_WithoutRulesApproved_ShowsErrorAndDoesNotCreateUser()
    {
        var email = NewEmail();
        var client = CreateClient();

        var response = await PostRegisterAsync(client, email, rulesApproved: false);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        // Сообщения валидации Blazor экранирует (кириллица — в &#x...;), поэтому декодируем
        WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()).ShouldContain("Согласитесь с правилами, чтобы продолжить");
        factory.CaptureEmail.GetConfirmEmailUrl(email).ShouldBeNull();

        // Пользователь не создан: повторная регистрация того же email проходит, а не считается дублем
        var retry = await PostRegisterAsync(client, email, rulesApproved: true);
        retry.StatusCode.ShouldBe(HttpStatusCode.Found);
        retry.Headers.Location!.ToString().ShouldContain("Account/RegisterConfirmation");
    }

    [Fact]
    public async Task Register_ExistingEmail_ShowsAlreadyRegistered()
    {
        var client = CreateClient();

        var response = await PostRegisterAsync(client, IdPortalApplicationFactory.TestUserEmail, rulesApproved: true);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        html.ShouldContain("Вы уже зарегистрировались");
        html.ShouldContain("Account/ForgotPassword");
        // ForgotPassword не шлёт письмо неподтверждённым — без этой ссылки тупик
        html.ShouldContain("Account/ResendEmailConfirmation");
    }

    [Fact]
    public async Task Register_MainHostReturnUrl_ReachesEmailAndLoginLink()
    {
        var email = NewEmail();
        var client = CreateClient();

        _ = await PostRegisterAsync(client, email, rulesApproved: true, returnUrl: MainHostReturnUrl);

        var confirmUrl = new Uri(factory.CaptureEmail.GetConfirmEmailUrl(email).ShouldNotBeNull());
        System.Web.HttpUtility.ParseQueryString(confirmUrl.Query)["returnUrl"].ShouldBe(MainHostReturnUrl);

        var confirmPage = await client.GetAsync(confirmUrl.PathAndQuery);
        var loginLink = GetLoginLink(await confirmPage.AsHtmlDocument());

        loginLink.ShouldBe("https://localhost/Account/Login?returnUrl=%2Fgame%2F1");
    }

    [Fact]
    public async Task Register_ForeignReturnUrl_IsDropped()
    {
        var email = NewEmail();
        var client = CreateClient();

        _ = await PostRegisterAsync(client, email, rulesApproved: true, returnUrl: "https://evil.example/");

        var confirmUrl = new Uri(factory.CaptureEmail.GetConfirmEmailUrl(email).ShouldNotBeNull());
        confirmUrl.Query.ShouldNotContain("returnUrl");
        confirmUrl.Query.ShouldNotContain("evil");
    }

    [Fact]
    public async Task ConfirmEmail_ForeignReturnUrl_LoginLinkIgnoresIt()
    {
        var client = CreateClient();

        var page = await client.GetAsync(
            $"/Account/ConfirmEmail?userId=999999&code=xyz&returnUrl={Uri.EscapeDataString("https://evil.example/")}");

        GetLoginLink(await page.AsHtmlDocument()).ShouldBe("Account/Login");
    }

    [Fact]
    public async Task ResendEmailConfirmation_UnconfirmedUser_SendsEmail()
    {
        var response = await PostResendAsync(IdPortalApplicationFactory.TestUnconfirmedUserEmail);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldContain("мы отправили на него новое письмо");

        var confirmUrl = factory.CaptureEmail.GetConfirmEmailUrl(IdPortalApplicationFactory.TestUnconfirmedUserEmail);
        confirmUrl.ShouldNotBeNull();
        new Uri(confirmUrl).AbsolutePath.ShouldBe("/Account/ConfirmEmail");
    }

    [Fact]
    public async Task ResendEmailConfirmation_UnknownEmail_SameAnswerWithoutEmail()
    {
        var email = NewEmail();

        var response = await PostResendAsync(email);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldContain("мы отправили на него новое письмо");
        factory.CaptureEmail.GetConfirmEmailUrl(email).ShouldBeNull();
    }

    private HttpClient CreateClient()
        => factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private static string NewEmail() => $"register-{Guid.NewGuid():N}@joinrpg.ru";

    private static async Task<HttpResponseMessage> PostRegisterAsync(
        HttpClient client, string email, bool rulesApproved, string? returnUrl = null)
    {
        var url = returnUrl is null
            ? "/Account/Register"
            : $"/Account/Register?returnUrl={Uri.EscapeDataString(returnUrl)}";

        var doc = await (await client.GetAsync(url)).AsHtmlDocument();
        var fields = doc.GetFormFields();
        fields.Fill("Input.Email", email);
        fields.Fill("Input.Password", Password);
        fields.Fill("Input.ConfirmPassword", Password);
        fields.Fill("Input.RulesApproved", rulesApproved ? "true" : "false");

        return await client.PostAsync(doc.GetFormAction(url), new FormUrlEncodedContent(fields!));
    }

    private async Task<HttpResponseMessage> PostResendAsync(string email)
    {
        var client = CreateClient();
        const string url = "/Account/ResendEmailConfirmation";

        var doc = await (await client.GetAsync(url)).AsHtmlDocument();
        var fields = doc.GetFormFields();
        fields.Fill("Input.Email", email);

        return await client.PostAsync(doc.GetFormAction(url), new FormUrlEncodedContent(fields!));
    }

    private async Task<bool> TryLoginAsync(string email)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = true });

        var doc = await (await client.GetAsync("/Account/Login")).AsHtmlDocument();
        var fields = doc.GetFormFields();
        fields.Fill("Input.Email", email);
        fields.Fill("Input.Password", Password);

        var response = await client.PostAsync(doc.GetFormAction("/Account/Login"), new FormUrlEncodedContent(fields!));
        return response.RequestMessage!.RequestUri!.AbsolutePath != "/Account/Login";
    }

    private static string GetLoginLink(HtmlDocument doc)
        => WebUtility.HtmlDecode(
            doc.DocumentNode.SelectSingleNode("//a[@id='loginLink']").ShouldNotBeNull().GetAttributeValue("href", ""));
}
