using System.Net;
using JoinRpg.Common.WebInfrastructure;
using JoinRpg.IntegrationTest.TestInfrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace JoinRpg.IntegrationTest.Scenarios;

/// <summary>
/// Регистрация и подтверждение email переехали в IdPortal: Portal только редиректит туда.
/// </summary>
public class RegisterScenario(JoinApplicationFactory factory) : IClassFixture<JoinApplicationFactory>
{
    private JoinRpgHostNamesOptions HostNames => factory.Services.GetRequiredService<IOptions<JoinRpgHostNamesOptions>>().Value;

    private HttpClient CreateNonRedirectingClient()
        => factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    [Fact]
    public async Task RegisterRedirectsToIdPortalWithReturnUrl()
    {
        var response = await CreateNonRedirectingClient().GetAsync("account/register?returnUrl=%2Fgame%2F1");

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        var location = response.Headers.Location.ShouldNotBeNull();
        location.Authority.ShouldBe(HostNames.IdHost);
        location.AbsolutePath.ShouldBe("/Account/Register");
        QueryHelpers.ParseQuery(location.Query)["returnUrl"].ToString().ShouldBe($"https://{HostNames.MainHost}/game/1");
    }

    [Fact]
    public async Task ConfirmEmailFromOldLetterRedirectsToIdPortalWithSameCode()
    {
        // Сырой токен Identity — base64 со знаками, которые надо экранировать в URL
        const string rawCode = "CfDJ8+abc/def==";

        var response = await CreateNonRedirectingClient().GetAsync(
            $"Account/ConfirmEmail?userId=1&code={Uri.EscapeDataString(rawCode)}");

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        var location = response.Headers.Location.ShouldNotBeNull();
        location.Authority.ShouldBe(HostNames.IdHost);
        location.AbsolutePath.ShouldBe("/Account/ConfirmEmail");
        var query = QueryHelpers.ParseQuery(location.Query);
        query["userId"].ToString().ShouldBe("1");
        query["code"].ToString().ShouldBe(rawCode);
    }
}
