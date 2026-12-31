using System.Net;
using JoinRpg.IdPortal.Client.OAuth;
using JoinRpg.IdPortal.Client.OAuthAdmin;
using JoinRpg.IdPortal.OAuthServer.Cimd;
using Microsoft.AspNetCore.Mvc.Testing;
using OpenIddict.Abstractions;

namespace JoinRpg.IdPortal.Test.Scenarios;

/// <summary>API админки OAuth-клиентов: кому доступен, что отклоняет, как отдаёт секреты.</summary>
[Collection("IdPortal")]
public class OAuthClientsAdminApiScenario(IdPortalApplicationFactory factory)
{
    private const string ListPage = "/admin/oauthclients";
    private const string Api = "/webapi/admin/oauth-clients";

    private readonly string clientId = $"test-admin-api-{Guid.NewGuid():N}";

    /// <summary>Эндпоинты берутся из маршрутов: новый попадёт в проверку сам.</summary>
    [Fact]
    public async Task EveryWebApiEndpoint_RefusesAnonymousWithoutRedirect()
    {
        var client = CreateClient();

        foreach (var (method, uri) in GetEndpoints("/webapi/"))
        {
            (await SendAsync(client, method, uri)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized, $"{method} {uri}");
        }
    }

    [Fact]
    public async Task EveryAdminEndpoint_RefusesNonAdmin()
    {
        var client = await LoginAsync(IdPortalApplicationFactory.TestPlayerEmail, IdPortalApplicationFactory.TestPlayerPassword);

        foreach (var (method, uri) in GetEndpoints("/webapi/admin/"))
        {
            (await SendAsync(client, method, uri)).StatusCode.ShouldBe(HttpStatusCode.Forbidden, $"{method} {uri}");
        }
    }

    [Fact]
    public async Task EveryPost_RefusesRequestWithoutAntiforgeryToken()
    {
        var client = await LoginAdminAsync();

        foreach (var (method, uri) in GetEndpoints("/webapi/").Where(e => e.Method != HttpMethod.Get))
        {
            var response = await SendAsync(client, method, uri);

            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, $"{method} {uri}");
            (await GetProblemTitleAsync(response)).ShouldStartWith("Страница устарела", customMessage: $"{method} {uri}");
        }
    }

    [Fact]
    public async Task Client_CreatedEditedRotatedAndDeleted()
    {
        var client = await LoginAdminAsync();
        var token = await client.GetIslandAntiforgeryTokenAsync(ListPage);

        var created = await client.PostWebApiAsync($"{Api}/create", NewClient(), token);
        created.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        var firstSecret = await GetSecretAsync(created);
        (await IsSecretValidAsync(firstSecret.ShouldNotBeNull())).ShouldBeTrue();

        var details = await GetDetailsAsync(client);
        details.IsCimd.ShouldBeFalse();
        details.Client.Scopes.ShouldBe(new OAuthScopeSet { OpenId = true });
        details.Client.DisplayName = "Новое название";
        // Конфиденциальный клиент сохраняет прежний секрет.
        (await GetSecretAsync(await client.PostWebApiAsync($"{Api}/update", details.Client, token))).ShouldBeNull();
        (await GetDetailsAsync(client)).Client.DisplayName.ShouldBe("Новое название");
        (await IsSecretValidAsync(firstSecret)).ShouldBeTrue();

        var newSecret = await GetSecretAsync(
            await client.PostWebApiAsync($"{Api}/regenerate-secret", new OAuthClientRequest(clientId), token));
        (await IsSecretValidAsync(firstSecret)).ShouldBeFalse();
        (await IsSecretValidAsync(newSecret.ShouldNotBeNull())).ShouldBeTrue();

        (await GetListAsync(client)).ShouldContain(c => c.ClientId == clientId);
        (await client.PostWebApiAsync($"{Api}/delete", new OAuthClientRequest(clientId), token))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await GetListAsync(client)).ShouldNotContain(c => c.ClientId == clientId);
    }

    /// <summary>
    /// Вкладка, открытая до появления поля, адреса возврата после выхода не присылает и не должна их стирать (#6380).
    /// Тело запроса — анонимный тип: в нём поля нет вовсе, как у старого клиента.
    /// </summary>
    [Fact]
    public async Task PostLogoutUris_KeptWhenMissingInRequest_RemovedWhenEmpty()
    {
        const string postLogoutUri = "https://example.com/signout";
        var client = await LoginAdminAsync();
        var token = await client.GetIslandAntiforgeryTokenAsync(ListPage);
        var model = NewClient();
        model.PostLogoutRedirectUris = postLogoutUri;
        _ = await GetSecretAsync(await client.PostWebApiAsync($"{Api}/create", model, token));

        _ = await GetSecretAsync(await client.PostWebApiAsync(
            $"{Api}/update", new { model.ClientId, model.RedirectUris, model.Scopes }, token));
        (await GetDetailsAsync(client)).Client.PostLogoutRedirectUris.ShouldBe(postLogoutUri);

        model.PostLogoutRedirectUris = "";
        _ = await GetSecretAsync(await client.PostWebApiAsync($"{Api}/update", model, token));
        (await GetDetailsAsync(client)).Client.PostLogoutRedirectUris.ShouldBe("");
    }

    [Fact]
    public async Task ResourceServer_CreatedWithSecret()
    {
        var client = await LoginAdminAsync();
        var token = await client.GetIslandAntiforgeryTokenAsync(ListPage);

        var secret = await GetSecretAsync(await client.PostWebApiAsync(
            $"{Api}/create-resource-server", new OAuthResourceServerModel { ClientId = clientId }, token));

        (await IsSecretValidAsync(secret.ShouldNotBeNull())).ShouldBeTrue();
    }

    public static TheoryData<OAuthClientModel, string> InvalidClients() => new()
    {
        { NewClient(m => m.ClientId = ""), "Укажите Client ID" },
        { NewClient(m => m.ClientId = new string('x', 101)), "не должен превышать 100 символов" },
        { NewClient(m => m.DisplayName = new string('x', 201)), "не должно превышать 200 символов" },
        { NewClient(m => m.RedirectUris = ""), "Укажите хотя бы один Redirect URI" },
        { NewClient(m => m.RedirectUris = "https://example.com/callback\nне адрес"), "Некорректный URI: не адрес" },
        { NewClient(m => m.PostLogoutRedirectUris = "https://example.com/signout\nне адрес"), "после выхода: не адрес" },
        { NewClient(m => m.PostLogoutRedirectUris = "/signout"), "после выхода: /signout" },
        { NewClient(m => m.PostLogoutRedirectUris = "javascript:alert(1)"), "после выхода: javascript:alert(1)" },
        { NewClient(m => m.PostLogoutRedirectUris = "https://example.com/#signout"), "после выхода: https://example.com/#signout" },
        { NewClient(m => m.Scopes = new()), "Выберите хотя бы один scope." },
        { NewClient(m => m.Scopes.JoinRpgRead = true), "Нельзя одновременно выдавать scope" },
    };

    /// <summary>Форму можно обойти, поэтому сервер проверяет всё сам.</summary>
    [Theory]
    [MemberData(nameof(InvalidClients))]
    public async Task InvalidClient_IsRefusedWithReason(OAuthClientModel model, string reason)
    {
        var client = await LoginAdminAsync();
        var token = await client.GetIslandAntiforgeryTokenAsync(ListPage);

        var response = await client.PostWebApiAsync($"{Api}/create", model, token);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await GetProblemTitleAsync(response)).ShouldContain(reason);
    }

    [Fact]
    public async Task MissingClient_Returns404()
    {
        var client = await LoginAdminAsync();
        var token = await client.GetIslandAntiforgeryTokenAsync(ListPage);
        var request = new OAuthClientRequest(clientId);

        (await client.GetAsync($"{Api}/details?clientId={clientId}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.PostWebApiAsync($"{Api}/update", NewClient(), token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.PostWebApiAsync($"{Api}/delete", request, token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.PostWebApiAsync($"{Api}/regenerate-secret", request, token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task PublicClient_HasNoSecretToRegenerate()
    {
        var client = await LoginAdminAsync();
        var token = await client.GetIslandAntiforgeryTokenAsync(ListPage);
        var model = NewClient();
        model.ClientType = OAuthClientTypeChoice.Public;
        (await GetSecretAsync(await client.PostWebApiAsync($"{Api}/create", model, token))).ShouldBeNull();

        (await client.PostWebApiAsync($"{Api}/regenerate-secret", new OAuthClientRequest(clientId), token))
            .StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    /// <summary>Правка стёрла бы метку CIMD, и клиент стал бы входить без согласия.</summary>
    [Fact]
    public async Task CimdClient_CannotBeEdited()
    {
        var client = await LoginAdminAsync();
        var token = await client.GetIslandAntiforgeryTokenAsync(ListPage);
        _ = await GetSecretAsync(await client.PostWebApiAsync($"{Api}/create", NewClient(), token));
        await MarkAsCimdAsync();

        (await GetDetailsAsync(client)).IsCimd.ShouldBeTrue();
        (await client.PostWebApiAsync($"{Api}/update", NewClient(), token)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task TakenClientId_IsRefusedAndKeepsSecret()
    {
        var client = await LoginAdminAsync();
        var token = await client.GetIslandAntiforgeryTokenAsync(ListPage);
        var secret = await GetSecretAsync(await client.PostWebApiAsync($"{Api}/create", NewClient(), token));

        await ShouldBeTakenAsync(client, token, clientId);

        (await IsSecretValidAsync(secret.ShouldNotBeNull())).ShouldBeTrue();
    }

    /// <summary>Создание поверх CIMD-клиента стёрло бы его метку, даже если документ сейчас недоступен.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CimdClientId_IsTaken(bool documentAvailable)
    {
        var cimdId = PublishCimdDocument();
        using (var scope = factory.Services.CreateScope())
        {
            var manager = (CimdApplicationManager)scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
            (await manager.EnsurePersistedAsync(cimdId)).ShouldNotBeNull();
        }
        if (!documentAvailable)
        {
            factory.Cimd.Unpublish(cimdId);
        }
        var client = await LoginAdminAsync();

        var token = await client.GetIslandAntiforgeryTokenAsync(ListPage);

        await ShouldBeTakenAsync(client, token, cimdId);

        (await IsCimdAsync(client, cimdId)).ShouldBeTrue();
        // Иначе клиента с умершим доменом нельзя было бы убрать из списка.
        (await client.PostWebApiAsync($"{Api}/delete", new OAuthClientRequest(cimdId), token))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await GetListAsync(client)).ShouldNotContain(c => c.ClientId == cimdId);
    }

    /// <summary>Регистрация администратора главнее документа, пока приложение ещё не подключалось (ADR012 §3).</summary>
    [Fact]
    public async Task CimdDocumentWithoutClient_DoesNotTakeClientId()
    {
        var cimdId = PublishCimdDocument();
        var client = await LoginAdminAsync();

        var response = await client.PostWebApiAsync(
            $"{Api}/create", NewClient(m => m.ClientId = cimdId), await client.GetIslandAntiforgeryTokenAsync(ListPage));

        (await GetSecretAsync(response)).ShouldNotBeNull();
        (await IsCimdAsync(client, cimdId)).ShouldBeFalse();
    }

    private string PublishCimdDocument()
    {
        var cimdId = $"https://taken-{Guid.NewGuid():N}.example.com/client.json";
        factory.Cimd.Publish(cimdId, $$"""
            {
              "client_id": "{{cimdId}}",
              "client_name": "Приложение",
              "redirect_uris": ["http://localhost/callback"],
              "token_endpoint_auth_method": "none"
            }
            """);
        return cimdId;
    }

    private static async Task<bool> IsCimdAsync(HttpClient client, string id)
        => (await client.GetFromJsonAsync<OAuthClientDetails>($"{Api}/details?clientId={Uri.EscapeDataString(id)}"))
            .ShouldNotBeNull().IsCimd;

    private static async Task ShouldBeTakenAsync(HttpClient client, string token, string takenId)
    {
        HttpResponseMessage[] responses =
        [
            await client.PostWebApiAsync($"{Api}/create", NewClient(m => m.ClientId = takenId), token),
            await client.PostWebApiAsync($"{Api}/create-resource-server", new OAuthResourceServerModel { ClientId = takenId }, token),
        ];
        foreach (var response in responses)
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            (await GetProblemTitleAsync(response)).ShouldContain("уже занят");
        }
    }

    [Fact]
    public async Task EditPage_TakesUrlClientIdFromQuery()
    {
        var page = await (await LoginAdminAsync()).GetAsync("/admin/oauthclients/edit?clientId=https%3A%2F%2Fexample.com%2F%3Fa%3D1%26b%3D2");

        WebUtility.HtmlDecode((await page.AsHtmlDocument()).DocumentNode.InnerText)
            .ShouldContain("Редактировать OAuth-клиент «https://example.com/?a=1&b=2»");
    }

    [Theory]
    [InlineData("/admin/oauthclients")]
    [InlineData("/admin/oauthclients/create")]
    [InlineData("/admin/oauthclients/create-resource-server")]
    [InlineData("/admin/oauthclients/edit?clientId=some-client")]
    public async Task Page_IsOnlyForAdmin(string page)
    {
        var anonymous = await CreateClient().GetAsync(page);
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Found);
        anonymous.Headers.Location!.ToString().ShouldContain("/Account/Login");

        var player = await LoginAsync(IdPortalApplicationFactory.TestPlayerEmail, IdPortalApplicationFactory.TestPlayerPassword);
        (await player.GetStringAsync(page)).ShouldNotContain("\"type\":\"webassembly\"");

        (await (await LoginAdminAsync()).GetStringAsync(page)).ShouldContain("\"type\":\"webassembly\"");
    }

    /// <summary>
    /// Данные приходят вместе со страницей, а не после загрузки WASM. Пререндер берёт их мимо API с его проверкой роли,
    /// поэтому не администратору они не должны попасть и в HTML.
    /// </summary>
    [Theory]
    [InlineData("/admin/oauthclients")]
    [InlineData("/admin/oauthclients/edit?clientId=")]
    public async Task Page_IsPrerenderedWithDataOnlyForAdmin(string page)
    {
        const string redirectUri = "https://prerender.example.com/callback";
        var admin = await LoginAdminAsync();
        var token = await admin.GetIslandAntiforgeryTokenAsync("/admin/oauthclients/create");
        _ = await GetSecretAsync(await admin.PostWebApiAsync(
            $"{Api}/create", NewClient(m => (m.ClientId, m.RedirectUris) = (clientId, redirectUri)), token));
        var url = page.EndsWith('=') ? page + clientId : page;

        var adminPage = await admin.GetStringAsync(url);
        adminPage.ShouldContain(redirectUri);
        WebApiHelpers.IslandStateContains(adminPage, redirectUri).ShouldBeTrue();

        var player = await LoginAsync(IdPortalApplicationFactory.TestPlayerEmail, IdPortalApplicationFactory.TestPlayerPassword);
        var playerPage = await player.GetStringAsync(url);
        playerPage.ShouldNotContain(redirectUri);
        WebApiHelpers.IslandStateContains(playerPage, redirectUri).ShouldBeFalse();
    }

    private OAuthClientModel NewClient() => NewClient(m => m.ClientId = clientId);

    private static OAuthClientModel NewClient(Action<OAuthClientModel> change)
    {
        var model = new OAuthClientModel
        {
            ClientId = "test-admin-api-invalid",
            DisplayName = "Клиент",
            RedirectUris = "https://example.com/callback",
            Scopes = new OAuthScopeSet { OpenId = true },
        };
        change(model);
        return model;
    }

    private List<(HttpMethod Method, string Uri)> GetEndpoints(string prefix)
    {
        var endpoints = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Select(e => (e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods, Uri: "/" + e.RoutePattern.RawText!.TrimStart('/')))
            .Where(e => e.HttpMethods is not null && e.Uri.StartsWith(prefix, StringComparison.Ordinal))
            .SelectMany(e => e.HttpMethods!.Select(method => (new HttpMethod(method), e.Uri)))
            .ToList();
        endpoints.ShouldNotBeEmpty();
        return endpoints;
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string uri)
        => client.SendAsync(new HttpRequestMessage(method, uri)
        {
            Content = method == HttpMethod.Get ? null : JsonContent.Create(new { }),
        });

    private static async Task<string?> GetSecretAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<OAuthClientSecretResponse>()).ShouldNotBeNull().Secret;
    }

    private static async Task<string> GetProblemTitleAsync(HttpResponseMessage response)
    {
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
        return (await response.Content.ReadFromJsonAsync<Microsoft.AspNetCore.Mvc.ProblemDetails>())?.Title ?? "";
    }

    private async Task<OAuthClientDetails> GetDetailsAsync(HttpClient client)
        => (await client.GetFromJsonAsync<OAuthClientDetails>($"{Api}/details?clientId={clientId}")).ShouldNotBeNull();

    private static async Task<List<OAuthClientListItem>> GetListAsync(HttpClient client)
        => (await client.GetFromJsonAsync<List<OAuthClientListItem>>(Api)).ShouldNotBeNull();

    private async Task<bool> IsSecretValidAsync(string secret)
    {
        using var scope = factory.Services.CreateScope();
        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        return await manager.ValidateClientSecretAsync((await manager.FindByClientIdAsync(clientId)).ShouldNotBeNull(), secret);
    }

    private async Task MarkAsCimdAsync()
    {
        using var scope = factory.Services.CreateScope();
        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var application = (await manager.FindByClientIdAsync(clientId)).ShouldNotBeNull();
        var descriptor = new OpenIddictApplicationDescriptor();
        await manager.PopulateAsync(descriptor, application);
        descriptor.Properties[CimdApplicationManager.OriginPropertyName] = System.Text.Json.JsonSerializer.SerializeToElement(true);
        await manager.UpdateAsync(application, descriptor);
    }

    private HttpClient CreateClient()
        => factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private Task<HttpClient> LoginAdminAsync()
        => LoginAsync(IdPortalApplicationFactory.TestAdminEmail, IdPortalApplicationFactory.TestAdminPassword);

    private async Task<HttpClient> LoginAsync(string email, string password)
    {
        var client = CreateClient();
        var doc = await (await client.GetAsync("/Account/Login")).AsHtmlDocument();
        var fields = doc.GetFormFields();
        fields.Fill("Input.Email", email);
        fields.Fill("Input.Password", password);
        _ = await client.PostAsync(doc.GetFormAction("/Account/Login"), new FormUrlEncodedContent(fields!));
        return client;
    }
}
