using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using JoinRpg.Common.WebInfrastructure;
using JoinRpg.Portal.Infrastructure.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace JoinRpg.Portal.Test.Identity;

/// <summary>
/// Настройки входа через IdPortal и разбор его ошибок (#6380) — на настоящем <see cref="OpenIdConnectHandler"/>, без IdPortal.
/// Вход целиком проверяет <c>PortalSsoScenario</c> в интеграционных тестах.
/// </summary>
public class IdPortalLoginTest
{
    private const string AuthorizeUrl = "https://id.joinrpg.example/connect/authorize";
    private const string EndSessionUrl = "https://id.joinrpg.example/connect/endsession";

    [Fact]
    public async Task Challenge_AsksOnlyForUserIdByCodeWithPkce()
    {
        await using var app = await StartAppAsync();

        var (location, _) = await StartLoginAsync(app, "/game/1");

        location.GetLeftPart(UriPartial.Path).ShouldBe(AuthorizeUrl);
        var query = QueryHelpers.ParseQuery(location.Query);
        query["client_id"].ToString().ShouldBe("joinrpg-portal");
        query["response_type"].ToString().ShouldBe("code");
        query["scope"].ToString().ShouldBe("openid");
        query["code_challenge_method"].ToString().ShouldBe("S256");
        // Возврат GET-запросом: для кода это умолчание протокола, поэтому параметра нет
        query.ShouldNotContainKey("response_mode");
        // Хост — из запроса: на dev у Portal их два
        query["redirect_uri"].ToString().ShouldBe("https://portal.example/signin-joinrpg");
    }

    /// <summary>
    /// Ошибку узнаём по тексту, а он принадлежит ASP.NET Core. Если текст изменится, вход из письма о регистрации
    /// начнёт заканчиваться страницей ошибки.
    /// </summary>
    [Fact]
    public async Task NoCorrelationCookie_IsRecognizedAndLoginStartsAgainOnce()
    {
        await using var app = await StartAppAsync();
        var (location, _) = await StartLoginAsync(app, "/game/1?tab=roles");

        var retry = await ReturnFromIdPortalAsync(app, location, cookies: null);
        retry.GetLeftPart(UriPartial.Path).ShouldBe(AuthorizeUrl);

        var failed = await ReturnFromIdPortalAsync(app, retry, cookies: null);
        ShouldBeLoginFailed(failed, LoginFailureReason.Unknown, "/game/1?tab=roles");
    }

    [Fact]
    public async Task OtherError_IsShownWithoutRetry()
    {
        await using var app = await StartAppAsync();
        var (location, cookies) = await StartLoginAsync(app, "/game/1");

        var failed = await ReturnFromIdPortalAsync(app, location, cookies, "error=server_error");

        ShouldBeLoginFailed(failed, LoginFailureReason.Unknown, "/game/1");
    }

    [Theory]
    [InlineData("/search?q=эльф", "/search?q=%D1%8D%D0%BB%D1%8C%D1%84")]
    [InlineData("/search?q=%D1%8D%2F1", "/search?q=%D1%8D%2F1")]
    [InlineData("https://evil.example/", "/")]
    [InlineData("//evil.example/", "/")]
    [InlineData("/\\evil.example/", "/")]
    [InlineData("~/game/1", "/")]
    public async Task ReturnUrl_IsLocalAndEscaped(string returnUrl, string expected)
    {
        await using var app = await StartAppAsync();
        var (location, cookies) = await StartLoginAsync(app, returnUrl);

        ShouldBeLoginFailed(
            await ReturnFromIdPortalAsync(app, location, cookies, "error=server_error"), LoginFailureReason.Unknown, expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?code=code&state=broken")]
    public async Task CallbackWithoutValidState_IsShownWithoutRetry(string query)
    {
        await using var app = await StartAppAsync();

        ShouldBeLoginFailed(await GetLocationAsync(app, IdPortalLogin.CallbackPath + query), LoginFailureReason.Unknown, "/");
    }

    [Fact]
    public void OtherExceptions_AreNotCorrelationFailure()
    {
        IdPortalLogin.IsCorrelationFailure(null).ShouldBeFalse();
        IdPortalLogin.IsCorrelationFailure(new AuthenticationFailureException("Unable to unprotect the message.State.")).ShouldBeFalse();
    }

    [Fact]
    public async Task SignOut_SendsClientIdAndReturnAddress()
    {
        await using var app = await StartAppAsync();

        var location = await GetLocationAsync(app, "/logout");

        location.GetLeftPart(UriPartial.Path).ShouldBe(EndSessionUrl);
        var query = QueryHelpers.ParseQuery(location.Query);
        query["client_id"].ToString().ShouldBe("joinrpg-portal");
        query["post_logout_redirect_uri"].ToString().ShouldBe("https://portal.example/signout-callback-joinrpg");

        var back = await GetLocationAsync(
            app, QueryHelpers.AddQueryString(IdPortalLogin.SignedOutCallbackPath, "state", query["state"].ToString()));
        back.PathAndQuery.ShouldBe("/after-logout");
    }

    [Fact]
    public async Task SignedOutCallbackWithoutState_LeadsHome()
    {
        await using var app = await StartAppAsync();

        (await GetLocationAsync(app, IdPortalLogin.SignedOutCallbackPath)).PathAndQuery.ShouldBe("/");
    }

    [Fact]
    public async Task IdPortalUnavailable_LoginAndLogoutDoNotFail()
    {
        await using var app = await StartAppAsync(backchannel: new UnavailableHandler());

        ShouldBeLoginFailed(
            await GetLocationAsync(app, "/login?returnUrl=%2Fgame%2F1"), LoginFailureReason.IdPortalUnavailable, "/game/1");
        (await GetLocationAsync(app, "/logout")).PathAndQuery.ShouldBe("/");
    }

    /// <summary>Например, IdPortal откатили на версию, где страницы выхода ещё нет.</summary>
    [Fact]
    public async Task MetadataWithoutEndpoints_LoginAndLogoutDoNotFail()
    {
        await using var app = await StartAppAsync(metadata: new OpenIdConnectConfiguration());

        ShouldBeLoginFailed(
            await GetLocationAsync(app, "/login?returnUrl=%2Fgame%2F1"), LoginFailureReason.IdPortalUnavailable, "/game/1");
        (await GetLocationAsync(app, "/logout")).PathAndQuery.ShouldBe("/");
    }

    /// <summary>Метаданные загружаются по одному, но ждать своей очереди дольше предела никто не должен.</summary>
    [Fact]
    public async Task IdPortalHangs_SimultaneousRequestsDoNotWaitForEachOther()
    {
        await using var app = await StartAppAsync(backchannel: new HangingHandler(), metadataTimeout: TimeSpan.FromSeconds(1));
        var stopwatch = Stopwatch.StartNew();

        var logins = Enumerable.Range(0, 8).Select(_ => GetLocationAsync(app, "/login?returnUrl=%2Fgame%2F1")).ToList();
        var logouts = Enumerable.Range(0, 8).Select(_ => GetLocationAsync(app, "/logout")).ToList();

        foreach (var location in await Task.WhenAll(logins))
        {
            ShouldBeLoginFailed(location, LoginFailureReason.IdPortalUnavailable, "/game/1");
        }
        (await Task.WhenAll(logouts)).ShouldAllBe(location => location.PathAndQuery == "/");
        // По очереди вышло бы не меньше 16 секунд
        stopwatch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(8));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task IdPortalHangs_ErrorIsLoggedOnlyIfUserIsStillWaiting(bool isConnectionClosed)
    {
        var logs = new RecordingLoggerProvider();
        await using var app = await StartAppAsync(
            backchannel: new HangingHandler(),
            metadataTimeout: isConnectionClosed ? TimeSpan.FromMinutes(1) : TimeSpan.FromMilliseconds(100),
            logs: logs);
        using var scope = app.Services.CreateScope();
        using var connection = new CancellationTokenSource();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider, RequestAborted = connection.Token };

        var login = context.ChallengeIdPortalAsync("/game/1");
        if (isConnectionClosed)
        {
            await connection.CancelAsync();
        }
        await login;

        logs.Levels.Contains(LogLevel.Error).ShouldBe(!isConnectionClosed);
    }

    [Fact]
    public async Task Scheme_IsNotShownAmongSocialLogins()
    {
        await using var app = await StartAppAsync();

        var scheme = await app.Services.GetRequiredService<IAuthenticationSchemeProvider>()
            .GetSchemeAsync(IdPortalLogin.AuthenticationScheme);

        scheme.ShouldNotBeNull().DisplayName.ShouldBeNull();
    }

    [Fact]
    public async Task WithoutClientId_SchemeIsNotRegistered()
    {
        await using var app = await StartAppAsync(clientId: "");

        (await app.Services.GetRequiredService<IAuthenticationSchemeProvider>().GetSchemeAsync(IdPortalLogin.AuthenticationScheme))
            .ShouldBeNull();
    }

    [Fact]
    public async Task WithoutClientSecret_DoesNotStart()
        => (await Should.ThrowAsync<InvalidOperationException>(() => StartAppAsync(clientSecret: "")))
            .Message.ShouldContain("ClientSecret");

    private static async Task<WebApplication> StartAppAsync(
        string clientId = "joinrpg-portal", string clientSecret = "secret",
        HttpMessageHandler? backchannel = null, TimeSpan? metadataTimeout = null, ILoggerProvider? logs = null,
        OpenIdConnectConfiguration? metadata = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        if (logs is not null)
        {
            _ = builder.Logging.AddProvider(logs);
        }
        _ = builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["JoinRpgOidc:ClientId"] = clientId,
            ["JoinRpgOidc:ClientSecret"] = clientSecret,
            ["JoinRpgOidc:MetadataTimeout"] = (metadataTimeout ?? TimeSpan.FromSeconds(5)).ToString(),
        });
        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie();
        _ = builder.Services.AddIdPortalLogin(
            builder.Configuration.GetSection(IdPortalLoginOptions.SectionName),
            new JoinRpgHostNamesOptions
            {
                MainHost = "portal.example",
                IdHost = "id.joinrpg.example",
                KogdaIgraHost = "",
                RatingHost = "",
            });
        _ = builder.Services.Configure<OpenIdConnectOptions>(IdPortalLogin.AuthenticationScheme, options =>
        {
            if (backchannel is null)
            {
                options.Configuration = metadata ?? new OpenIdConnectConfiguration
                {
                    AuthorizationEndpoint = AuthorizeUrl,
                    EndSessionEndpoint = EndSessionUrl,
                };
            }
            else
            {
                options.BackchannelHttpHandler = backchannel;
            }
        });

        var app = builder.Build();
        app.UseAuthentication();
        app.MapGet("/login", (HttpContext context, string? returnUrl) => context.ChallengeIdPortalAsync(returnUrl));
        app.MapGet("/logout", (HttpContext context) => context.SignOutIdPortalAsync("/after-logout"));
        await app.StartAsync();
        return app;
    }

    private static async Task<(Uri Location, string Cookies)> StartLoginAsync(WebApplication app, string returnUrl)
    {
        var response = await SendAsync(app, QueryHelpers.AddQueryString("/login", "returnUrl", returnUrl), cookies: null);
        return (response.Headers.Location.ShouldNotBeNull(),
            string.Join("; ", response.Headers.GetValues("Set-Cookie").Select(cookie => cookie.Split(';')[0])));
    }

    /// <summary>IdPortal возвращает на Portal со <c>state</c> из адреса, на который его отправили.</summary>
    private static async Task<Uri> ReturnFromIdPortalAsync(
        WebApplication app, Uri authorizeLocation, string? cookies, string result = "code=code")
    {
        var state = QueryHelpers.ParseQuery(authorizeLocation.Query)["state"].ToString();
        return await GetLocationAsync(
            app, QueryHelpers.AddQueryString($"{IdPortalLogin.CallbackPath}?{result}", "state", state), cookies);
    }

    private static async Task<Uri> GetLocationAsync(WebApplication app, string url, string? cookies = null)
    {
        var response = await SendAsync(app, url, cookies);
        response.StatusCode.ShouldBe(HttpStatusCode.Found);
        return new Uri(new Uri("https://portal.example"), response.Headers.Location.ShouldNotBeNull());
    }

    private static Task<HttpResponseMessage> SendAsync(WebApplication app, string url, string? cookies)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "https://portal.example" + url);
        if (cookies is not null)
        {
            request.Headers.Add("Cookie", cookies);
        }
        return app.GetTestClient().SendAsync(request);
    }

    private static void ShouldBeLoginFailed(Uri location, LoginFailureReason reason, string returnUrl)
    {
        location.AbsolutePath.ShouldBe(IdPortalLogin.LoginFailedPath);
        var query = QueryHelpers.ParseQuery(location.Query);
        query["reason"].ToString().ShouldBe(reason.ToString());
        query["returnUrl"].ToString().ShouldBe(returnUrl);
    }

    private sealed class UnavailableHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => throw new HttpRequestException("IdPortal недоступен");
    }

    private sealed class RecordingLoggerProvider : ILoggerProvider, ILogger
    {
        private readonly ConcurrentQueue<LogLevel> levels = new();

        public IReadOnlyCollection<LogLevel> Levels => levels;

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => levels.Enqueue(logLevel);

        public void Dispose() { }
    }

    private sealed class HangingHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new UnreachableException();
        }
    }
}
