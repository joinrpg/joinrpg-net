using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace JoinRpg.IdPortal.Test.Scenarios;

[Collection("IdPortal")]
public class LoginScenario(IdPortalApplicationFactory factory)
{
    [Fact]
    public async Task Login_WithValidCredentials_Succeeds()
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = true });

        var loginPage = await client.GetAsync("/Account/Login");
        loginPage.StatusCode.ShouldBe(HttpStatusCode.OK);

        var doc = await loginPage.AsHtmlDocument();
        var fields = doc.GetFormFields();
        fields.Fill("Input.Email", IdPortalApplicationFactory.TestUserEmail);
        fields.Fill("Input.Password", IdPortalApplicationFactory.TestUserPassword);

        var loginResponse = await client.PostAsync("/Account/Login", new FormUrlEncodedContent(fields!));

        // After successful login, should land on /
        loginResponse.RequestMessage!.RequestUri!.AbsolutePath.ShouldBe("/");
        loginResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Login_WithWrongPassword_ShowsError()
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = true });

        var loginPage = await client.GetAsync("/Account/Login");
        var doc = await loginPage.AsHtmlDocument();
        var fields = doc.GetFormFields();
        fields.Fill("Input.Email", IdPortalApplicationFactory.TestUserEmail);
        fields.Fill("Input.Password", "WrongPassword!");

        var loginResponse = await client.PostAsync(doc.GetFormAction("/Account/Login"), new FormUrlEncodedContent(fields!));

        loginResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        var responseDoc = await loginResponse.AsHtmlDocument();
        WebUtility.HtmlDecode(responseDoc.DocumentNode.InnerHtml).ShouldContain("Не найден логин или пароль");
        // Введённый пароль не возвращается в HTML формы (#6406)
        responseDoc.DocumentNode.InnerHtml.ShouldNotContain("WrongPassword!");
    }

    [Fact]
    public async Task Login_ShowsStatusMessageFromRedirect()
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var request = new HttpRequestMessage(HttpMethod.Get, "/Account/Login");
        // Так IdentityRedirectManager.RedirectToWithStatus передаёт сообщение на следующую страницу
        request.Headers.Add("Cookie", $"Identity.StatusMessage={Uri.EscapeDataString("Ошибка: сессия входа истекла")}");

        var response = await client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        html.ShouldContain("Ошибка: сессия входа истекла");
        html.ShouldContain("join-alert--danger");
    }

    [Fact]
    public async Task Login_WithUnconfirmedEmail_ShowsError()
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = true });

        var loginPage = await client.GetAsync("/Account/Login");
        var doc = await loginPage.AsHtmlDocument();
        var fields = doc.GetFormFields();
        fields.Fill("Input.Email", IdPortalApplicationFactory.TestUnconfirmedUserEmail);
        fields.Fill("Input.Password", IdPortalApplicationFactory.TestUserPassword);

        var loginResponse = await client.PostAsync(doc.GetFormAction("/Account/Login"), new FormUrlEncodedContent(fields!));

        loginResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        loginResponse.RequestMessage!.RequestUri!.AbsolutePath.ShouldBe("/Account/Login");
        WebUtility.HtmlDecode(await loginResponse.Content.ReadAsStringAsync()).ShouldContain("Email ещё не подтверждён");
    }
}
