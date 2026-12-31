using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using JoinRpg.IdPortal.OAuthServer;
using JoinRpg.IdPortal.OAuthServer.Cimd;
using JoinRpg.Web.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;
using OpenIddict.Validation;

namespace JoinRpg.IdPortal.Test.Scenarios;

/// <summary>
/// CIMD — client_id в виде HTTPS-URL (ADR012 §3). Проверяется именно встраивание в OpenIddict:
/// что подменённый менеджер резолвит такого клиента на обоих эндпоинтах, что redirect_uri
/// сверяется с документом и что строка в БД заводится только после аутентификации.
/// Сетевая часть подменена (<see cref="FakeCimdMetadataLoader"/>): тестовый хост живёт на
/// loopback, куда защита от SSRF справедливо не пускает. Она покрыта юнит-тестами.
/// </summary>
[Collection("IdPortal")]
public class CimdScenario(IdPortalApplicationFactory factory)
{
    private const string RedirectUri = "http://localhost/cimd-callback";

    [Fact]
    public async Task Discovery_AdvertisesCimdSupport()
    {
        // §5 драфта: без этого флага клиент даже не попробует CIMD.
        var discovery = await factory.CreateClient()
            .GetFromJsonAsync<Dictionary<string, JsonElement>>("/.well-known/openid-configuration");

        discovery.ShouldNotBeNull();
        discovery.ShouldContainKey(CimdRegistration.SupportedMetadataParameter);
        discovery[CimdRegistration.SupportedMetadataParameter].GetBoolean().ShouldBeTrue();
    }

    [Theory]
    [InlineData("/.well-known/openid-configuration")]
    [InlineData("/.well-known/oauth-authorization-server")]
    public async Task Discovery_TokenEndpointAuthMethods_FitPublicClients(string metadataUrl)
    {
        var metadata = await factory.CreateClient().GetFromJsonAsync<JsonElement>(metadataUrl);

        // ChatGPT умеет none и private_key_jwt и предпочитает второй, а его ключей у нас нет (#6711).
        ReadStrings("token_endpoint_auth_methods_supported")
            .ShouldBe(["none", "client_secret_post", "client_secret_basic"], ignoreOrder: true);

        // Интроспекцию вызывает Portal с секретом — без аутентификации она не объявляется.
        var introspection = ReadStrings("introspection_endpoint_auth_methods_supported");
        introspection.ShouldContain("client_secret_basic");
        introspection.ShouldNotContain("none");

        string?[] ReadStrings(string name) =>
            [.. metadata.GetProperty(name).EnumerateArray().Select(x => x.GetString())];
    }

    [Fact]
    public async Task Token_WithoutClientAuthentication_IssuesAndRefreshesTokens()
    {
        var clientId = PublishDocument();
        var client = await LoginAsync();

        var issued = await ExchangeCodeAsync(client, clientId, ChatGptScopes);

        var refreshed = await PostTokenRequestAsync(client,
        [
            new("grant_type", "refresh_token"),
            new("refresh_token", issued.GetProperty("refresh_token").GetString()),
            new("client_id", clientId),
        ]);
        refreshed.GetProperty("access_token").GetString().ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public async Task Authorize_WithCimdClientId_ResolvesClientAndAsksForConsent()
    {
        var clientId = PublishDocument();
        var client = await LoginAsync();

        var response = await client.GetAsync(BuildAuthorizeUrl(clientId));

        // Дошли до экрана согласия — значит клиент опознан по документу, хотя строки в БД нет.
        response.StatusCode.ShouldBe(HttpStatusCode.Found);
        response.Headers.Location!.ToString().ShouldStartWith("/oauth/consent");
    }

    [Fact]
    public async Task Authorize_RedirectUriIsCheckedAgainstDocument()
    {
        var clientId = PublishDocument();
        var client = await LoginAsync();

        // Оба запроса — один и тот же клиент, отличается только redirect_uri. Проверять надо
        // именно парой: отказ сам по себе ничего не доказывает, ведь неизвестный клиент тоже
        // даёт 400, и тест проходил бы даже без поддержки CIMD.
        var fromDocument = await client.GetAsync(BuildAuthorizeUrl(clientId));
        var notFromDocument = await client.GetAsync(
            BuildAuthorizeUrl(clientId, redirectUri: "http://localhost/not-in-document"));

        fromDocument.StatusCode.ShouldBe(HttpStatusCode.Found);
        // Перенаправлять некуда — OpenIddict отвечает ошибкой, а не редиректом.
        notFromDocument.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Authorize_DocumentUnavailable_IsRejectedWhileSameShapeClientWorks()
    {
        var published = PublishDocument();
        var unpublished = $"https://unknown-{Guid.NewGuid():N}.example.com/client.json";
        var client = await LoginAsync();

        // Опять пара: URL одинаковой формы, разница только в том, что по одному документ
        // отдаётся, а по другому нет.
        var withDocument = await client.GetAsync(BuildAuthorizeUrl(published));
        var withoutDocument = await client.GetAsync(BuildAuthorizeUrl(unpublished));

        withDocument.StatusCode.ShouldBe(HttpStatusCode.Found);
        withoutDocument.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Authorize_Anonymous_DoesNotCreateApplicationRow()
    {
        // Ключевое ограничение: иначе кто угодно смог бы засорять таблицу приложений,
        // подставляя произвольные URL в client_id, без единого залогиненного пользователя.
        var clientId = PublishDocument();
        var anonymous = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await anonymous.GetAsync(BuildAuthorizeUrl(clientId));

        response.StatusCode.ShouldBe(HttpStatusCode.Found); // уводит на логин
        (await CountApplicationRowsAsync(clientId)).ShouldBe(0);
    }

    [Fact]
    public async Task Authorize_ConsentGranted_PersistsApplicationRow()
    {
        var clientId = PublishDocument();
        var client = await LoginAsync();

        (await CountApplicationRowsAsync(clientId)).ShouldBe(0);

        var response = await client.AuthorizeWithConsentAsync(BuildAuthorizeUrl(clientId), projectIds: [factory.TestProjectId]);

        response.StatusCode.ShouldBe(HttpStatusCode.Found);
        response.Headers.Location!.ToString().ShouldStartWith(RedirectUri, Case.Insensitive);

        // Строка обязана появиться: у Authorizations и Tokens внешний ключ на приложение,
        // без неё выданные токены не связались бы с клиентом.
        (await CountApplicationRowsAsync(clientId)).ShouldBe(1);
    }

    [Fact]
    public async Task Authorize_RepeatedConsent_DoesNotDuplicateApplicationRow()
    {
        var clientId = PublishDocument();
        var client = await LoginAsync();

        for (var i = 0; i < 2; i++)
        {
            var response = await client.AuthorizeWithConsentAsync(BuildAuthorizeUrl(clientId), projectIds: [factory.TestProjectId]);
            response.StatusCode.ShouldBe(HttpStatusCode.Found);
        }

        (await CountApplicationRowsAsync(clientId)).ShouldBe(1);
    }

    [Fact]
    public async Task AdminRegisteredClient_WithHttpsUrlClientId_IsNotOverriddenByDocument()
    {
        // HTTPS-URL в client_id бывает и у обычного клиента: именно так регистрируется resource
        // server, у которого идентификатор равен URI ресурса. Если CIMD перехватит такую строку,
        // конфигурацию администратора начнёт диктовать владелец этого URL.
        var clientId = $"https://admin-{Guid.NewGuid():N}.example.com/mcp";
        const string ownRedirectUri = "http://localhost/admin-callback";

        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<IOAuthClientService>()
                .CreateClientAsync(
                    clientId,
                    "Клиент, зарегистрированный администратором",
                    [new Uri(ownRedirectUri)],
                    OAuthClientType.Public,
                    [JoinRpgScopes.Read],
                    allowRefreshToken: false);
        }

        // А теперь по тому же URL появляется документ с совершенно другим redirect_uri.
        PublishDocument(clientId, RedirectUri);

        var client = await LoginAsync();

        // Пара: отличается только redirect_uri. Действовать должен тот, что внёс администратор.
        var fromRegistration = await client.GetAsync(BuildAuthorizeUrl(clientId, ownRedirectUri));
        var fromDocument = await client.GetAsync(BuildAuthorizeUrl(clientId, RedirectUri));

        fromRegistration.StatusCode.ShouldBe(HttpStatusCode.Found);
        fromDocument.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CimdCreatedRow_IsStillRefreshedFromDocument()
    {
        var clientId = PublishDocument();
        var client = await LoginAsync();

        // Своя строка в БД появляется после согласия — и она не должна «замораживать» документ.
        var consent = await client.AuthorizeWithConsentAsync(BuildAuthorizeUrl(clientId), projectIds: [factory.TestProjectId]);
        consent.StatusCode.ShouldBe(HttpStatusCode.Found);
        (await CountApplicationRowsAsync(clientId)).ShouldBe(1);

        // Клиент переехал: старый redirect_uri из документа убран, объявлен новый.
        const string movedRedirectUri = "http://localhost/cimd-callback-moved";
        PublishDocument(clientId, movedRedirectUri);

        var moved = await client.GetAsync(BuildAuthorizeUrl(clientId, movedRedirectUri));
        var stale = await client.GetAsync(BuildAuthorizeUrl(clientId, RedirectUri));

        moved.StatusCode.ShouldBe(HttpStatusCode.Found);
        stale.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    /// <summary>
    /// Клиент подключился до появления нового scope, и в его строке в БД этого права нет. Права
    /// берутся из кода, поэтому вход с новым scope не должен падать с ID2051.
    /// </summary>
    [Theory]
    [InlineData(JoinRpgScopes.CommentsWrite)]
    [InlineData(JoinRpgScopes.PlotsWrite)]
    public async Task CimdCreatedRow_SavedBeforeNewScope_GetsPermissionAndAsksForNewConsent(string newScope)
    {
        var clientId = PublishDocument();
        var client = await LoginAsync();
        ShouldReturnCode(await client.AuthorizeWithConsentAsync(
            BuildAuthorizeUrl(clientId), projectIds: [factory.TestProjectId]));
        await RemoveSavedScopePermissionAsync(clientId, newScope);
        (await GetSavedPermissionsAsync(clientId)).ShouldNotContain(ScopePermission(newScope));

        var widerScope = $"{JoinRpgScopes.Read} {newScope}";
        var response = await client.GetAsync(BuildAuthorizeUrl(clientId, scope: widerScope));

        // Прежнее согласие уже нового запроса — спрашиваем снова.
        response.StatusCode.ShouldBe(HttpStatusCode.Found);
        response.Headers.Location!.ToString().ShouldStartWith("/oauth/consent");
        (await GetSavedPermissionsAsync(clientId)).ShouldContain(ScopePermission(newScope));

        ShouldReturnCode(await client.AuthorizeWithConsentAsync(
            BuildAuthorizeUrl(clientId, scope: widerScope), projectIds: [factory.TestProjectId]));
        var principal = await ValidateTokenAsync(await IssueTokenAsync(client, clientId, widerScope));
        principal.HasScope(newScope).ShouldBeTrue();
        principal.GetClaim(OAuthConsent.ProjectsClaimType).ShouldBe(factory.TestProjectId.ToString());
    }

    /// <summary>Без joinrpg.read выбора проектов на экране нет — значит, и доступа к ним нет.</summary>
    [Theory]
    [InlineData(JoinRpgScopes.CommentsWrite)]
    [InlineData(JoinRpgScopes.PlotsWrite)]
    public async Task Authorize_WriteScopeWithoutRead_GrantsNoProjects(string writeScope)
    {
        var clientId = PublishDocument();
        var client = await LoginAsync();

        (await GetConsentPageTextByUrlAsync(client, BuildAuthorizeUrl(clientId, scope: writeScope)))
            .ShouldNotContain("Выберите проекты");

        // Поле проекта, дописанное в форму вручную, ничего не даёт.
        ShouldReturnCode(await client.AuthorizeWithConsentAsync(
            BuildAuthorizeUrl(clientId, scope: writeScope), projectIds: [factory.TestProjectId]));

        var principal = await ValidateTokenAsync(await IssueTokenAsync(client, clientId, writeScope));
        principal.HasScope(writeScope).ShouldBeTrue();
        principal.HasClaim(OAuthConsent.ProjectsClaimType).ShouldBeFalse();
    }

    [Fact]
    public async Task CimdCreatedRow_DocumentDisappeared_IsRejected()
    {
        var clientId = PublishDocument();
        var client = await LoginAsync();

        var consent = await client.AuthorizeWithConsentAsync(BuildAuthorizeUrl(clientId), projectIds: [factory.TestProjectId]);
        consent.StatusCode.ShouldBe(HttpStatusCode.Found);
        (await CountApplicationRowsAsync(clientId)).ShouldBe(1);

        factory.Cimd.Unpublish(clientId);

        // §4.3: документ недоступен — клиент неизвестен. Откат на сохранённую строку означал бы,
        // что права CIMD-клиента живут в БД дольше, чем его документ.
        var afterDocumentGone = await client.GetAsync(BuildAuthorizeUrl(clientId, RedirectUri));

        afterDocumentGone.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task OrdinaryClientIds_StillResolveFromDatabase()
    {
        // Подмена менеджера не должна ломать обычных клиентов.
        var client = await LoginAsync();

        var response = await client.GetAsync(
            $"/connect/authorize?client_id={IdPortalApplicationFactory.TestClientId}" +
            "&response_type=code&scope=openid" +
            $"&redirect_uri={Uri.EscapeDataString(IdPortalApplicationFactory.TestRedirectUri)}" +
            $"&code_challenge={Uri.EscapeDataString(CreateChallenge())}&code_challenge_method=S256");

        response.StatusCode.ShouldBe(HttpStatusCode.Found);
        response.Headers.Location!.ToString()
            .ShouldStartWith(IdPortalApplicationFactory.TestRedirectUri, Case.Insensitive);
    }

    // Согласие для CIMD-клиента обязательно при любых scope (#6698): базовые сведения об аккаунте
    // он получает даже без joinrpg.*, а сам клиент никем не проверен.

    [Theory]
    [InlineData("")]
    [InlineData("openid")]
    [InlineData("openid offline_access")]
    [InlineData("offline_access")]
    public async Task Authorize_WithoutJoinRpgScopes_AsksForConsentOnce(string scope)
    {
        var clientId = PublishDocument();
        var client = await LoginAsync();
        var authorizeUrl = BuildAuthorizeUrl(clientId, scope: scope);

        var first = await client.GetAsync(authorizeUrl);
        first.StatusCode.ShouldBe(HttpStatusCode.Found);
        first.Headers.Location!.ToString().ShouldStartWith("/oauth/consent");

        ShouldReturnCode(await client.AuthorizeWithConsentAsync(authorizeUrl));

        // Тот же набор scope второй раз — уже без экрана.
        ShouldReturnCode(await client.GetAsync(authorizeUrl));
    }

    [Fact]
    public async Task Authorize_WithoutJoinRpgScopes_ConsentDenied_ReturnsAccessDenied()
    {
        var clientId = PublishDocument();
        var client = await LoginAsync();
        var authorizeUrl = BuildAuthorizeUrl(clientId, scope: "openid");

        var response = await client.AuthorizeWithConsentAsync(authorizeUrl, grant: false);

        response.StatusCode.ShouldBe(HttpStatusCode.Found);
        var location = response.Headers.Location!.ToString();
        location.ShouldStartWith(RedirectUri, Case.Insensitive);
        location.ShouldContain("error=access_denied");

        // Отказ не запоминается как согласие.
        var next = await client.GetAsync(authorizeUrl);
        next.Headers.Location!.ToString().ShouldStartWith("/oauth/consent");
    }

    [Fact]
    public async Task Authorize_ConsentForOpenIdOnly_DoesNotCoverJoinRpgScopes()
    {
        var clientId = PublishDocument();
        var client = await LoginAsync();
        ShouldReturnCode(await client.AuthorizeWithConsentAsync(BuildAuthorizeUrl(clientId, scope: "openid")));

        var response = await client.GetAsync(BuildAuthorizeUrl(clientId));

        response.StatusCode.ShouldBe(HttpStatusCode.Found);
        response.Headers.Location!.ToString().ShouldStartWith("/oauth/consent");
    }

    [Fact]
    public async Task AdminRegisteredClient_WithHttpsUrlClientId_OidcLoginSkipsConsent()
    {
        // Признак CIMD — происхождение строки, а не вид client_id.
        var clientId = $"https://admin-{Guid.NewGuid():N}.example.com/login";
        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<IOAuthClientService>()
                .CreateClientAsync(
                    clientId,
                    "Сайт, зарегистрированный администратором",
                    [new Uri(RedirectUri)],
                    OAuthClientType.Public,
                    ["openid", "email", "profile"],
                    allowRefreshToken: false);
        }
        PublishDocument(clientId, RedirectUri);
        var client = await LoginAsync();

        ShouldReturnCode(await client.GetAsync(BuildAuthorizeUrl(clientId, scope: "openid email profile")));
    }

    [Fact]
    public async Task ConsentPage_ListsEverythingClientReceives()
    {
        const string basicInfo = "Основные сведения об аккаунте";
        const string projectsRead = "Чтение данных ваших проектов";
        const string charactersWrite = "Создание и правка персонажей";
        var client = await LoginAsync();

        var basic = await GetConsentPageTextAsync(client, "openid");
        basic.ShouldContain(basicInfo);
        basic.ShouldNotContain(projectsRead);
        basic.ShouldNotContain(charactersWrite);
        basic.ShouldNotContain(LongTermAccess);

        var full = await GetConsentPageTextAsync(
            client, $"offline_access {JoinRpgScopes.Read} {JoinRpgScopes.CharactersWrite}");
        full.ShouldContain(basicInfo);
        full.ShouldContain(projectsRead);
        full.ShouldContain(charactersWrite);
        full.ShouldContain(LongTermAccess);
    }

    private const string LongTermAccess = "Доступ сохранится, пока вы его не отзовёте";

    /// <summary>
    /// Perplexity просит только joinrpg.* — без offline_access. Refresh-токен всё равно нужен, иначе
    /// подключение отваливается через час; о долгом доступе пользователя предупреждает экран согласия.
    /// </summary>
    [Fact]
    public async Task Token_OfflineAccessNotRequested_IsStillRefreshable()
    {
        const string scope = $"{JoinRpgScopes.Read} {JoinRpgScopes.PlotsWrite}";
        var clientId = PublishDocument();
        var client = await LoginAsync();

        (await GetConsentPageTextByUrlAsync(client, BuildAuthorizeUrl(clientId, scope: scope))).ShouldContain(LongTermAccess);

        var issued = await ExchangeCodeAsync(client, clientId, scope);
        // Второй раз — чтобы убедиться, что и обновление возвращает новый refresh-токен.
        var refreshed = await RefreshAsync(issued);
        var refreshedAgain = await RefreshAsync(refreshed);

        // Прав сверх запрошенных клиент не получает.
        foreach (var response in new[] { issued, refreshed, refreshedAgain })
        {
            (await ValidateTokenAsync(response.GetProperty("access_token").GetString()!))
                .GetScopes().ShouldBe(scope.Split(' '), ignoreOrder: true);
        }

        Task<JsonElement> RefreshAsync(JsonElement previous) => PostTokenRequestAsync(client,
        [
            new("grant_type", "refresh_token"),
            new("refresh_token", previous.GetProperty("refresh_token").GetString()),
            new("client_id", clientId),
        ]);
    }

    [Fact]
    public async Task Token_WithoutJoinRpgScopes_NoRefreshTokenUnlessRequested()
    {
        var issued = await ExchangeCodeAsync(await LoginAsync(), PublishDocument(), "openid");

        issued.TryGetProperty("refresh_token", out _).ShouldBeFalse();
    }

    /// <summary>Галочка «Refresh token» в админке остаётся главной.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AdminRegisteredMcpClient_RefreshTokenOnlyWhenAllowed(bool allowRefreshToken)
    {
        var clientId = $"admin-refresh-{Guid.NewGuid():N}";
        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<IOAuthClientService>()
                .CreateClientAsync(
                    clientId, "Клиент администратора", [new Uri(RedirectUri)], OAuthClientType.Public,
                    [JoinRpgScopes.Read], allowRefreshToken);
        }
        var client = await LoginAsync();

        (await GetConsentPageTextByUrlAsync(client, BuildAuthorizeUrl(clientId)))
            .Contains(LongTermAccess).ShouldBe(allowRefreshToken);
        (await ExchangeCodeAsync(client, clientId, JoinRpgScopes.Read))
            .TryGetProperty("refresh_token", out _).ShouldBe(allowRefreshToken);
    }

    [Theory]
    [InlineData(JoinRpgScopes.Read, true)]
    [InlineData("openid", false)]
    public async Task Token_HasMcpAudienceAndClaims_OnlyWithJoinRpgScopes(string scope, bool hasMcpClaims)
    {
        var clientId = PublishDocument();
        var client = await LoginAsync();

        // В обоих случаях сначала даём широкое согласие с проектом: оно покрывает и узкий запрос,
        // но расширять его токен не должно.
        ShouldReturnCode(await client.AuthorizeWithConsentAsync(
            BuildAuthorizeUrl(clientId, scope: $"openid {JoinRpgScopes.Read}"), projectIds: [factory.TestProjectId]));

        var token = await IssueTokenAsync(client, clientId, scope);

        // Разбираем сам токен, а не ответ интроспекции: без аудитории она не показывает claims,
        // даже если они в токене есть.
        var principal = await ValidateTokenAsync(token);
        principal.GetAudiences().ShouldBe(hasMcpClaims ? [$"https://{IdPortalApplicationFactory.MainHost}/mcp"] : []);
        principal.HasClaim(JoinClaimTypes.DisplayName).ShouldBe(hasMcpClaims);
        principal.HasClaim(OAuthConsent.ProjectsClaimType).ShouldBe(hasMcpClaims);
    }

    [Fact]
    public async Task CimdClient_CannotBeEditedByAdmin()
    {
        // Правка стёрла бы метку CIMD, и клиент стал бы входить без согласия.
        var clientId = PublishDocument();
        var client = await LoginAsync();
        ShouldReturnCode(await client.AuthorizeWithConsentAsync(BuildAuthorizeUrl(clientId)));

        using (var scope = factory.Services.CreateScope())
        {
            await Should.ThrowAsync<InvalidOperationException>(
                scope.ServiceProvider.GetRequiredService<IOAuthClientService>().UpdateClientAsync(
                    clientId, "Новое название", [new Uri(RedirectUri)], OAuthClientType.Public,
                    ["openid"], allowRefreshToken: false));
        }

        (await client.GetAsync(BuildAuthorizeUrl(clientId, scope: "openid")))
            .Headers.Location!.ToString().ShouldStartWith("/oauth/consent");
    }

    /// <summary>Ровно этот набор scope присылает ChatGPT (#6699).</summary>
    private const string ChatGptScopes = $"openid email offline_access {JoinRpgScopes.Read}";

    [Fact]
    public async Task ConsentPage_EmailRequested_ShowsAddress()
    {
        var client = await LoginAsync();

        (await GetConsentPageTextAsync(client, ChatGptScopes))
            .ShouldContain($"Адрес электронной почты: {IdPortalApplicationFactory.TestUserEmail}");
        (await GetConsentPageTextAsync(client, JoinRpgScopes.Read)).ShouldNotContain("Адрес электронной почты");
    }

    /// <summary>
    /// Адрес возврата показывается, только если его хост отличается от домена CIMD, и берётся
    /// из запроса, а не из всего списка в документе.
    /// </summary>
    [Theory]
    [InlineData("https://{host}/callback", null)]
    [InlineData("https://other.example.net/callback", "other.example.net")]
    [InlineData("http://localhost/callback", "localhost")]
    [InlineData("http://localhost:43575/callback", "localhost")]
    public async Task ConsentPage_ShowsReturnHost_OnlyWhenDiffersFromCimdHost(string redirectUriTemplate, string? shownHost)
    {
        const string returnText = "После подтверждения вас вернёт на:";

        var host = $"app-{Guid.NewGuid():N}.example.com";
        var clientId = $"https://{host}/client.json";
        PublishDocument(
            clientId,
            $"https://{host}/callback", "https://other.example.net/callback", "http://localhost/callback");
        var client = await LoginAsync();

        var text = await GetConsentPageTextByUrlAsync(
            client, BuildAuthorizeUrl(clientId, redirectUriTemplate.Replace("{host}", host)));

        text.ShouldContain($"Приложение находится на домене {host}.");

        if (shownHost is null)
        {
            text.ShouldNotContain(returnText);
        }
        else
        {
            text.ShouldContain($"{returnText} {shownHost}");
            // Остальные адреса документа к этому запросу не относятся.
            text.ShouldNotContain($"{shownHost},");
        }
    }

    /// <summary>Адреса в запросе нет или он чужой — показываем все хосты, кроме домена CIMD.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("&redirect_uri=https%3A%2F%2Fevil.example.org%2Fcallback")]
    public async Task ConsentPage_WithoutValidRedirectUri_ShowsAllForeignHosts(string redirectUriParameter)
    {
        var host = $"app-{Guid.NewGuid():N}.example.com";
        var clientId = $"https://{host}/client.json";
        PublishDocument(
            clientId,
            $"https://{host}/callback", "https://other.example.net/callback", "http://localhost/callback");
        var client = await LoginAsync();

        var page = await client.GetAsync(
            $"/oauth/consent?client_id={Uri.EscapeDataString(clientId)}&scope=openid{redirectUriParameter}");

        page.StatusCode.ShouldBe(HttpStatusCode.OK);
        WebUtility.HtmlDecode((await page.AsHtmlDocument()).DocumentNode.InnerText)
            .ShouldContain("После подтверждения вас вернёт на: other.example.net, localhost");
    }

    [Fact]
    public async Task UserInfo_ChatGptScopes_ReturnsEmailButNotPhoneOrProfile()
    {
        var clientId = PublishDocument();
        var client = await LoginAsync();
        var token = await IssueTokenAsync(client, clientId, ChatGptScopes);

        var http = factory.CreateClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var claims = await http.GetFromJsonAsync<Dictionary<string, JsonElement>>("/connect/user_info");

        // Точный набор: лишний ключ означал бы, что клиент получил незаявленные данные.
        claims.ShouldNotBeNull();
        claims.Keys.ShouldBe(
            ["sub", "preferred_username", "profile", "email", "email_verified"], ignoreOrder: true);
        claims["email"].GetString().ShouldBe(IdPortalApplicationFactory.TestUserEmail);
    }

    /// <summary>Клиент просит всё, что объявлено в метаданных (так делает Grok, #6869), — получает только разрешённое.</summary>
    [Fact]
    public async Task Authorize_AllAdvertisedScopes_GrantsOnlyPermitted()
    {
        var metadata = await factory.CreateClient().GetFromJsonAsync<JsonElement>("/.well-known/oauth-authorization-server");
        string[] advertised = [.. metadata.GetProperty("scopes_supported").EnumerateArray().Select(x => x.GetString()!)];
        advertised.ShouldContain("phone");
        advertised.ShouldContain("profile");
        var greedyScope = string.Join(' ', advertised);
        string[] permitted = [.. advertised.Except(["phone", "profile"])];

        var clientId = PublishDocument();
        var client = await LoginAsync();

        // Экран согласия не обещает того, чего клиент не получит.
        var consentText = await GetConsentPageTextByUrlAsync(client, BuildAuthorizeUrl(clientId, scope: greedyScope));
        consentText.ShouldContain("Адрес электронной почты");
        consentText.ShouldNotContain("телефон", Case.Insensitive);
        consentText.ShouldNotContain("дата рождения", Case.Insensitive);

        // Обмен кода: фактический scope обязан быть в ответе (RFC 6749 §3.3).
        var issued = await ExchangeCodeAsync(client, clientId, greedyScope);
        ReadScopes(issued).ShouldBe(permitted, ignoreOrder: true);
        (await ValidateTokenAsync(issued.GetProperty("access_token").GetString()!))
            .GetScopes().ShouldBe(permitted, ignoreOrder: true);

        // И в сохранённом согласии лишнего нет: иначе оно сработало бы без вопроса, появись у клиента это право.
        (await GetConsentedScopesAsync(clientId)).ShouldBe(permitted, ignoreOrder: true);

        // Повторный вход с тем же набором — без экрана.
        ShouldReturnCode(await client.GetAsync(BuildAuthorizeUrl(clientId, scope: greedyScope)));

        // Обновление с исходным широким списком не обрывает подключение.
        var refreshed = await PostTokenRequestAsync(client,
        [
            new("grant_type", "refresh_token"),
            new("refresh_token", issued.GetProperty("refresh_token").GetString()),
            new("client_id", clientId),
            new("scope", greedyScope),
        ]);
        ReadScopes(refreshed).ShouldBe(permitted, ignoreOrder: true);

        static string[] ReadScopes(JsonElement response) => response.GetProperty("scope").GetString()!.Split(' ');
    }

    /// <summary>
    /// Право у клиента есть, но согласия на него не было — при обновлении не отбрасываем молча, а
    /// отказываем: так клиент узнает, что пользователя надо спросить заново.
    /// </summary>
    [Fact]
    public async Task Refresh_PermittedButNotConsentedScope_IsRejected()
    {
        var clientId = PublishDocument();
        var client = await LoginAsync();
        var issued = await ExchangeCodeAsync(client, clientId, ChatGptScopes);

        var response = await client.PostAsync("/connect/token", new FormUrlEncodedContent(
        [
            new("grant_type", "refresh_token"),
            new("refresh_token", issued.GetProperty("refresh_token").GetString()),
            new("client_id", clientId),
            new("scope", $"{ChatGptScopes} {JoinRpgScopes.CommentsWrite}"),
        ]));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).ShouldContain("invalid_grant");
    }

    /// <summary>Из запрошенного нельзя выдать ничего — это отказ, а не вход с пустым набором.</summary>
    [Fact]
    public async Task Authorize_NothingPermitted_IsRejected()
    {
        var clientId = PublishDocument();
        var client = await LoginAsync();

        var response = await client.GetAsync(BuildAuthorizeUrl(clientId, scope: "phone profile"));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).ShouldContain("ID2051");
    }

    [Fact]
    public async Task Authorize_UnknownScope_IsRejected()
    {
        var clientId = PublishDocument();
        var client = await LoginAsync();

        var response = await client.GetAsync(BuildAuthorizeUrl(clientId, scope: $"{ChatGptScopes} joinrpg.unknown"));

        // Ошибка может уйти клиенту редиректом или вернуться в теле ответа — важно, что дальше не пускаем.
        var answer = response.Headers.Location?.ToString() + await response.Content.ReadAsStringAsync();
        answer.ShouldContain("invalid_scope");
    }

    /// <summary>У клиента администратора с joinrpg.* лишнее отбрасывается, у обычного сайта — ошибка настройки.</summary>
    [Theory]
    [InlineData(JoinRpgScopes.Read, "phone offline_access", true)]
    [InlineData("openid", "phone", false)]
    public async Task AdminRegisteredClient_ExtraScope_DroppedOnlyForMcpClient(string allowedScope, string extraScopes, bool isAccepted)
    {
        var clientId = $"admin-extra-scope-{Guid.NewGuid():N}";
        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<IOAuthClientService>()
                .CreateClientAsync(
                    clientId, "Клиент администратора", [new Uri(RedirectUri)], OAuthClientType.Public,
                    [allowedScope], allowRefreshToken: false);
        }
        var client = await LoginAsync();

        var response = await client.GetAsync(BuildAuthorizeUrl(clientId, scope: $"{allowedScope} {extraScopes}"));

        if (isAccepted)
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Found);
            response.Headers.Location!.ToString().ShouldStartWith("/oauth/consent");
        }
        else
        {
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            (await response.Content.ReadAsStringAsync()).ShouldContain("ID2051");
        }
    }

    private async Task<string[]> GetConsentedScopesAsync(string clientId)
    {
        using var scope = factory.Services.CreateScope();
        var applicationManager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var authorizationManager = scope.ServiceProvider.GetRequiredService<IOpenIddictAuthorizationManager>();
        var application = (await applicationManager.FindByClientIdAsync(clientId)).ShouldNotBeNull();
        var scopes = new List<string>();
        await foreach (var authorization in authorizationManager.FindAsync(
            subject: null, client: await applicationManager.GetIdAsync(application),
            status: OpenIddictConstants.Statuses.Valid, type: OpenIddictConstants.AuthorizationTypes.Permanent, scopes: null))
        {
            scopes.AddRange(await authorizationManager.GetScopesAsync(authorization));
        }
        return [.. scopes];
    }

    private async Task<string> IssueTokenAsync(HttpClient client, string clientId, string scope) =>
        (await ExchangeCodeAsync(client, clientId, scope)).GetProperty("access_token").GetString().ShouldNotBeNull();

    /// <summary>Авторизация и обмен кода — без аутентификации клиента, только PKCE.</summary>
    private async Task<JsonElement> ExchangeCodeAsync(HttpClient client, string clientId, string scope)
    {
        var verifier = CreateVerifier();
        var authorize = await client.AuthorizeWithConsentAsync(
            BuildAuthorizeUrl(clientId, scope: scope, challenge: CreateChallenge(verifier)));
        ShouldReturnCode(authorize);

        return await PostTokenRequestAsync(client,
        [
            new("grant_type", "authorization_code"),
            new("code", System.Web.HttpUtility.ParseQueryString(authorize.Headers.Location!.Query)["code"]),
            new("redirect_uri", RedirectUri),
            new("client_id", clientId),
            new("code_verifier", verifier),
        ]);
    }

    private static async Task<JsonElement> PostTokenRequestAsync(HttpClient client, KeyValuePair<string?, string?>[] fields)
    {
        var response = await client.PostAsync("/connect/token", new FormUrlEncodedContent(fields));
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private Task<string> GetConsentPageTextAsync(HttpClient client, string scope) =>
        GetConsentPageTextByUrlAsync(client, BuildAuthorizeUrl(PublishDocument(), scope: scope));

    private static async Task<string> GetConsentPageTextByUrlAsync(HttpClient client, string authorizeUrl)
    {
        var authorize = await client.GetAsync(authorizeUrl);
        authorize.StatusCode.ShouldBe(HttpStatusCode.Found);
        var page = await client.GetAsync(authorize.Headers.Location!.ToString());
        page.StatusCode.ShouldBe(HttpStatusCode.OK);
        return WebUtility.HtmlDecode((await page.AsHtmlDocument()).DocumentNode.InnerText);
    }

    private static void ShouldReturnCode(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Found);
        var location = response.Headers.Location!.ToString();
        location.ShouldStartWith(RedirectUri, Case.Insensitive);
        location.ShouldContain("code=");
    }

    private string PublishDocument(bool loopbackOnly = false)
    {
        var clientId = $"https://app-{Guid.NewGuid():N}.example.com/client.json";
        PublishDocument(clientId, loopbackOnly ? "http://127.0.0.1:3000/callback" : RedirectUri);
        return clientId;
    }

    /// <summary>Выложить (или переложить) документ по заданному URL — с заданными redirect_uri.</summary>
    private void PublishDocument(string clientId, params string[] redirectUris) =>
        factory.Cimd.Publish(clientId, $$"""
            {
              "client_id": "{{clientId}}",
              "client_name": "Тестовый CIMD-клиент",
              "redirect_uris": {{JsonSerializer.Serialize(redirectUris)}},
              "token_endpoint_auth_method": "none"
            }
            """);

    private async Task<ClaimsPrincipal> ValidateTokenAsync(string token)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<OpenIddictValidationService>()
            .ValidateAccessTokenAsync(token);
    }

    private static string ScopePermission(string scope) => OpenIddictConstants.Permissions.Prefixes.Scope + scope;

    /// <summary>Права из строки в БД — мимо менеджера, который подменяет их свежими.</summary>
    private async Task<string[]> GetSavedPermissionsAsync(string clientId)
    {
        using var scope = factory.Services.CreateScope();
        var row = await scope.ServiceProvider.GetRequiredService<IdPortalDbContext>()
            .Set<OpenIddictEntityFrameworkCoreApplication>().SingleAsync(a => a.ClientId == clientId);
        return JsonSerializer.Deserialize<string[]>(row.Permissions.ShouldNotBeNull())!;
    }

    private async Task RemoveSavedScopePermissionAsync(string clientId, string scopeName)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IdPortalDbContext>();
        var row = await db.Set<OpenIddictEntityFrameworkCoreApplication>().SingleAsync(a => a.ClientId == clientId);
        var permissions = JsonSerializer.Deserialize<string[]>(row.Permissions.ShouldNotBeNull())!;
        row.Permissions = JsonSerializer.Serialize(permissions.Where(p => p != ScopePermission(scopeName)));
        _ = await db.SaveChangesAsync();
    }

    private async Task<int> CountApplicationRowsAsync(string clientId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IdPortalDbContext>();
        return await db.Set<OpenIddictEntityFrameworkCoreApplication>()
            .CountAsync(a => a.ClientId == clientId);
    }

    private async Task<HttpClient> LoginAsync()
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var loginPage = await client.GetAsync("/Account/Login");
        var doc = await loginPage.AsHtmlDocument();
        var fields = doc.GetFormFields();
        fields.Fill("Input.Email", IdPortalApplicationFactory.TestUserEmail);
        fields.Fill("Input.Password", IdPortalApplicationFactory.TestUserPassword);
        await client.PostAsync(doc.GetFormAction("/Account/Login"), new FormUrlEncodedContent(fields!));

        return client;
    }

    private static string BuildAuthorizeUrl(string clientId, string redirectUri = RedirectUri, string scope = JoinRpgScopes.Read, string? challenge = null) =>
        $"/connect/authorize?client_id={Uri.EscapeDataString(clientId)}" +
        "&response_type=code" +
        $"&scope={Uri.EscapeDataString(scope)}" +
        $"&redirect_uri={Uri.EscapeDataString(redirectUri)}" +
        $"&code_challenge={Uri.EscapeDataString(challenge ?? CreateChallenge())}&code_challenge_method=S256";

    private static string CreateChallenge() => CreateChallenge(CreateVerifier());

    private static string CreateChallenge(string verifier) =>
        Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));

    private static string CreateVerifier() => Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
