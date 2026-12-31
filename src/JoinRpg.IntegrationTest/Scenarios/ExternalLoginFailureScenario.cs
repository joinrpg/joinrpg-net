using System.Net;
using JoinRpg.IntegrationTest.TestInfrastructure;
using JoinRpg.Web.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;

namespace JoinRpg.IntegrationTest.Scenarios;

/// <summary>
/// Неудачный вход через соцсеть в Portal возвращает на форму входа с тем же returnUrl (#6380).
/// Ответы самой соцсети проверяют тесты IdPortal: обработчики общие.
/// </summary>
public class ExternalLoginFailureScenario(JoinApplicationFactory factory) : IClassFixture<JoinApplicationFactory>
{
    [Theory]
    [InlineData(false)] // Отмена: пользователь и так знает, что произошло
    [InlineData(true)]
    public async Task CallbackWithoutExternalCookieReturnsToLogin(bool failed)
    {
        const string returnUrl = "/game/1?x=1&y=2";
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var callbackUrl = QueryHelpers.AddQueryString("/Account/ExternalLoginCallback", "ReturnUrl", returnUrl);

        var callback = await client.GetAsync(failed ? ExternalLoginRemoteFailure.AddFailedFlag(callbackUrl) : callbackUrl);

        callback.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        var loginUrl = new Uri(new Uri("https://localhost"), callback.Headers.Location.ShouldNotBeNull());
        loginUrl.AbsolutePath.ShouldBe("/Account/Login", StringCompareShould.IgnoreCase);
        QueryHelpers.ParseQuery(loginUrl.Query)["returnUrl"].ToString().ShouldBe(returnUrl);

        var loginPage = await client.GetAsync(loginUrl.PathAndQuery);
        loginPage.StatusCode.ShouldBe(HttpStatusCode.OK);
        var text = WebUtility.HtmlDecode((await loginPage.AsHtmlDocument()).DocumentNode.InnerText);
        text.Contains("Не удалось войти через соцсеть").ShouldBe(failed);
    }
}
