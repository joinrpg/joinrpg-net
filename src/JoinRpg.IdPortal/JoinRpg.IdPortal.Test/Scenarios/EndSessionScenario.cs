using System.Net;
using HtmlAgilityPack;
using JoinRpg.IdPortal.Components.Pages;
using JoinRpg.IdPortal.OAuthServer;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using OpenIddict.Abstractions;

namespace JoinRpg.IdPortal.Test.Scenarios;

/// <summary>
/// Выход с сайта через <c>connect/endsession</c> (#6380): пользователь сам решает, выходить ли из аккаунта,
/// ссылкой сессию не завершить, а вернуть могут только на адрес, записанный у клиента.
/// </summary>
[Collection("IdPortal")]
public class EndSessionScenario(IdPortalApplicationFactory factory)
{
    private const string SiteHost = "site.example.com";
    private const string ReturnUri = $"https://{SiteHost}/signout-callback";
    private const string ForeignUri = "https://evil.example.com/";
    private const string State = "state-123 +&";
    private const string AntiforgeryField = "__RequestVerificationToken";

    [Theory]
    [InlineData(EndSession.Logout, false)]
    [InlineData(EndSession.Stay, true)]
    public async Task Button_ReturnsToSiteWithState(string decision, bool sessionSurvives)
    {
        var client = await LoginAsync();
        var page = await OpenLogoutPageAsync(client, await CreateClientAsync());

        var response = await SubmitAsync(client, page, decision);

        ShouldReturnToSite(response);
        (await IsLoggedInAsync(client)).ShouldBe(sessionSurvives);
    }

    [Fact]
    public async Task Get_WithSession_ShowsStaticPageAndKeepsSession()
    {
        var client = await LoginAsync();

        // Решение в адресе ничего не значит: иначе разлогинила бы чужая ссылка.
        var page = await OpenLogoutPageAsync(
            client, await CreateClientAsync(), $"&{EndSession.DecisionField}={EndSession.Logout}");

        GetText(page).ShouldContain($"Вы вышли с сайта {SiteHost}");
        page.DocumentNode.InnerHtml.ShouldNotContain("\"type\":\"server\"");
        (await IsLoggedInAsync(client)).ShouldBeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("forged")]
    public async Task Post_WithoutValidAntiforgeryToken_KeepsSessionAndAsksAgain(string? token)
    {
        var client = await LoginAsync();
        var page = await OpenLogoutPageAsync(client, await CreateClientAsync());
        var fields = page.GetFormFields(EndSession.EndpointPath);
        fields.Remove(AntiforgeryField).ShouldBeTrue();
        if (token is not null)
        {
            fields[AntiforgeryField] = token;
        }

        var response = await PostAsync(client, fields, EndSession.Logout);

        response.StatusCode.ShouldBe(HttpStatusCode.Found);
        response.Headers.Location!.ToString().ShouldStartWith($"{EndSession.EndpointPath}?");
        (await IsLoggedInAsync(client)).ShouldBeTrue();

        // По этому адресу снова та же страница, параметры не потеряны.
        var again = await client.GetAsync(response.Headers.Location);
        var pageAgain = await (await client.GetAsync(again.Headers.Location)).AsHtmlDocument();
        ShouldReturnToSite(await SubmitAsync(client, pageAgain, EndSession.Stay));
    }

    public enum BadRequest
    {
        ForeignReturnUri,
        UnknownClient,
        ReturnUriOfAnotherClient,
        NoClientId,
        ClientWithoutPermission,
    }

    public static TheoryData<BadRequest> BadRequests => new(Enum.GetValues<BadRequest>());

    /// <summary>
    /// Такие запросы отклоняются на GET и на POST, с сессией и без неё, и сессия остаётся. Токен у POST настоящий:
    /// отклонить должна именно сверка параметров.
    /// </summary>
    [Theory]
    [MemberData(nameof(BadRequests))]
    public async Task BadRequest_RejectedWithoutRedirect(BadRequest kind)
    {
        var (clientId, returnUri) = await CreateBadRequestAsync(kind);
        var client = await LoginAsync();
        var query = BuildQuery(clientId, returnUri);

        ShouldBeRejected(await client.GetAsync(EndSession.EndpointPath + query));
        ShouldBeRejected(await CreateAnonymousClient().GetAsync(EndSession.EndpointPath + query));

        var fields = (await OpenLogoutPageAsync(client, await CreateClientAsync())).GetFormFields(EndSession.EndpointPath);
        SetOrRemove(fields, OpenIddictConstants.Parameters.ClientId, clientId);
        SetOrRemove(fields, OpenIddictConstants.Parameters.PostLogoutRedirectUri, returnUri);
        ShouldBeRejected(await PostAsync(client, fields, EndSession.Logout));
        ShouldBeRejected(await PostAsync(client, fields, EndSession.Stay));

        (await IsLoggedInAsync(client)).ShouldBeTrue();
    }

    /// <summary>Страницу можно открыть и в обход connect/endsession — проверенным адрес от этого не становится.</summary>
    [Theory]
    [MemberData(nameof(BadRequests))]
    public async Task PageOpenedDirectly_WithBadRequest_NeverLeadsToSite(BadRequest kind)
    {
        var (clientId, returnUri) = await CreateBadRequestAsync(kind);
        var url = EndSession.PagePath + BuildQuery(clientId, returnUri);

        var client = await LoginAsync();
        var response = await client.GetAsync(url);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var page = await response.AsHtmlDocument();
        GetText(page).ShouldNotContain("Вы вышли с сайта");
        page.GetFormFields(EndSession.EndpointPath).Keys.ShouldBe([AntiforgeryField]);

        // Кнопки работают, но ведут на сам IdPortal.
        var submitted = await SubmitAsync(client, page, EndSession.Logout);
        submitted.Headers.Location!.ToString().ShouldBe(EndSession.PagePath);
        (await IsLoggedInAsync(client)).ShouldBeFalse();

        // Без сессии страница отправляет на connect/endsession, а он такой запрос отклоняет.
        var anonymous = CreateAnonymousClient();
        var redirect = await anonymous.GetAsync(url);
        redirect.StatusCode.ShouldBe(HttpStatusCode.Found);
        var location = new Uri(anonymous.BaseAddress!, redirect.Headers.Location!);
        location.Host.ShouldBe(anonymous.BaseAddress!.Host);
        location.AbsolutePath.ShouldBe(EndSession.EndpointPath);
        ShouldBeRejected(await anonymous.GetAsync(location));
    }

    [Fact]
    public async Task Get_WithoutSession_ReturnsToSiteAtOnce()
    {
        var response = await CreateAnonymousClient().GetAsync(
            EndSession.EndpointPath + BuildQuery(await CreateClientAsync(), ReturnUri));

        ShouldReturnToSite(response);
    }

    [Theory]
    [InlineData(EndSession.Logout, EndSession.PagePath, false)]
    [InlineData(EndSession.Stay, "/", true)]
    public async Task WithoutParameters_ButtonsStayOnIdPortal(string decision, string expectedPath, bool sessionSurvives)
    {
        var client = await LoginAsync();
        var redirect = await client.GetAsync(EndSession.EndpointPath);
        redirect.Headers.Location!.ToString().ShouldBe(EndSession.PagePath);
        var page = await (await client.GetAsync(redirect.Headers.Location)).AsHtmlDocument();
        GetText(page).ShouldContain("Вы вошли в аккаунт JoinRpg");

        var response = await SubmitAsync(client, page, decision);

        response.StatusCode.ShouldBe(HttpStatusCode.Found);
        response.Headers.Location!.ToString().ShouldBe(expectedPath);
        (await IsLoggedInAsync(client)).ShouldBe(sessionSurvives);
    }

    [Fact]
    public async Task WithoutParametersAndSession_ShowsLoggedOutPage()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync(EndSession.EndpointPath);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        GetText(await response.AsHtmlDocument()).ShouldContain("Вы вышли из аккаунта JoinRpg");
    }

    private static void ShouldReturnToSite(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Found);
        var location = response.Headers.Location!;
        location.GetLeftPart(UriPartial.Path).ShouldBe(ReturnUri);

        // Только state: ни решение, ни antiforgery-токен сайту не уходят.
        var parameters = QueryHelpers.ParseQuery(location.Query);
        parameters.Keys.ShouldBe([OpenIddictConstants.Parameters.State]);
        parameters[OpenIddictConstants.Parameters.State].ToString().ShouldBe(State);
    }

    private static void ShouldBeRejected(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Headers.Location.ShouldBeNull();
    }

    private static string GetText(HtmlDocument page) => WebUtility.HtmlDecode(page.DocumentNode.InnerText);

    private static void SetOrRemove(Dictionary<string, string?> fields, string name, string? value)
    {
        if (value is null)
        {
            _ = fields.Remove(name);
        }
        else
        {
            fields[name] = value;
        }
    }

    private static async Task<HtmlDocument> OpenLogoutPageAsync(HttpClient client, string clientId, string extraQuery = "")
    {
        var redirect = await client.GetAsync(EndSession.EndpointPath + BuildQuery(clientId, ReturnUri) + extraQuery);
        redirect.StatusCode.ShouldBe(HttpStatusCode.Found);
        redirect.Headers.Location!.ToString().ShouldStartWith($"{EndSession.PagePath}?");

        var page = await client.GetAsync(redirect.Headers.Location);
        page.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await page.AsHtmlDocument();
    }

    /// <summary>Нажимает кнопку так, как это сделал бы браузер: она должна быть в форме страницы.</summary>
    private static Task<HttpResponseMessage> SubmitAsync(HttpClient client, HtmlDocument page, string decision)
    {
        var form = page.DocumentNode.SelectSingleNode($"//form[@id='{OAuthLogoutPage.FormId}']");
        form.ShouldNotBeNull();
        form.GetAttributeValue("method", "").ShouldBe("post");
        form.SelectSingleNode($".//button[@type='submit' and @name='{EndSession.DecisionField}' and @value='{decision}']")
            .ShouldNotBeNull();

        return PostAsync(client, page.GetFormFields(EndSession.EndpointPath), decision);
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, Dictionary<string, string?> fields, string decision)
        => client.PostAsync(
            EndSession.EndpointPath,
            new FormUrlEncodedContent(new Dictionary<string, string?>(fields) { [EndSession.DecisionField] = decision }!));

    /// <summary>Спрашивает сервер: шапка с пользователем есть только у вошедших.</summary>
    private static async Task<bool> IsLoggedInAsync(HttpClient client)
    {
        var home = await client.GetAsync("/");
        return (await home.AsHtmlDocument()).DocumentNode.SelectSingleNode("//div[@class='user-info']") is not null;
    }

    private static QueryString BuildQuery(string? clientId, string returnUri)
        => QueryString.Create(EndSession.GetParameters(clientId, returnUri, State));

    private async Task<(string? ClientId, string ReturnUri)> CreateBadRequestAsync(BadRequest kind)
    {
        switch (kind)
        {
            case BadRequest.ForeignReturnUri:
                return (await CreateClientAsync(), ForeignUri);
            case BadRequest.UnknownClient:
                return ("no-such-client", ReturnUri);
            case BadRequest.ReturnUriOfAnotherClient:
                _ = await CreateClientAsync();
                return (await CreateClientAsync("https://another.example.com/signout"), ReturnUri);
            case BadRequest.NoClientId:
                _ = await CreateClientAsync();
                return (null, ReturnUri);
            case BadRequest.ClientWithoutPermission:
                var clientId = await CreateClientAsync();
                using (var scope = factory.Services.CreateScope())
                {
                    var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
                    var application = (await manager.FindByClientIdAsync(clientId)).ShouldNotBeNull();
                    var descriptor = new OpenIddictApplicationDescriptor();
                    await manager.PopulateAsync(descriptor, application);
                    descriptor.Permissions.Remove(OpenIddictConstants.Permissions.Endpoints.EndSession).ShouldBeTrue();
                    await manager.UpdateAsync(application, descriptor);
                }
                return (clientId, ReturnUri);
            default:
                throw new ArgumentOutOfRangeException(nameof(kind));
        }
    }

    private async Task<string> CreateClientAsync(string returnUri = ReturnUri)
    {
        var clientId = $"test-endsession-{Guid.NewGuid():N}";
        using var scope = factory.Services.CreateScope();
        _ = await scope.ServiceProvider.GetRequiredService<IOAuthClientService>().CreateClientAsync(
            clientId,
            "Тестовый сайт",
            [new Uri("https://site.example.com/signin")],
            OAuthClientType.Confidential,
            [OpenIddictConstants.Scopes.OpenId],
            allowRefreshToken: false,
            postLogoutRedirectUris: [new Uri(returnUri)]);
        return clientId;
    }

    private HttpClient CreateAnonymousClient()
        => factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private async Task<HttpClient> LoginAsync()
    {
        var client = CreateAnonymousClient();

        var loginPage = await client.GetAsync("/Account/Login");
        var doc = await loginPage.AsHtmlDocument();
        var fields = doc.GetFormFields();
        fields.Fill("Input.Email", IdPortalApplicationFactory.TestUserEmail);
        fields.Fill("Input.Password", IdPortalApplicationFactory.TestUserPassword);
        await client.PostAsync(doc.GetFormAction("/Account/Login"), new FormUrlEncodedContent(fields!));

        (await IsLoggedInAsync(client)).ShouldBeTrue();
        return client;
    }
}
