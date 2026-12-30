using System.Net;
using JoinRpg.Web.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;

namespace JoinRpg.IdPortal.Test.Scenarios;

[Collection("IdPortal")]
public class SessionRevocationScenario(IdPortalApplicationFactory factory)
{
    private const string ProtectedPage = "/Account/Manage/ChangePassword";
    private const string Password = "OldPassword123!";
    private const string NewPassword = "NewPassword123!";

    /// <summary>
    /// Смена пароля завершает остальные сессии за секунды, а не за 30 минут по умолчанию (#6380).
    /// </summary>
    [Fact]
    public async Task PasswordChange_RevokesOtherSessionsWithinSeconds()
    {
        const string email = "session-revocation@joinrpg.ru";
        var clock = new ShiftedClock();
        await using var host = CreateHost(clock);
        await CreateUserAsync(host, email);

        var otherSession = await LoginAsync(host, email);
        var currentSession = await LoginAsync(host, email);
        await ChangePasswordAsync(currentSession);

        clock.Shift = TimeSpan.FromSeconds(10);

        var otherResponse = await otherSession.GetAsync(ProtectedPage);
        otherResponse.StatusCode.ShouldBe(HttpStatusCode.Found);
        otherResponse.Headers.Location.ShouldNotBeNull().ToString().ShouldContain("/Account/Login");

        // Сменивший пароль остаётся в системе
        (await currentSession.GetAsync(ProtectedPage)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    /// <summary>
    /// Статика не проверяет cookie: иначе раз в 3 секунды файл читал бы пользователя из БД и вместе с новой cookie
    /// получал no-store, то есть выпадал из кеша браузера.
    /// </summary>
    [Fact]
    public async Task StaticAsset_WithExpiredInterval_KeepsCachingAndDoesNotRenewCookie()
    {
        const string email = "static-asset@joinrpg.ru";
        var clock = new ShiftedClock();
        await using var host = CreateHost(clock);
        await CreateUserAsync(host, email);
        var session = await LoginAsync(host, email);
        var page = await (await session.GetAsync(ProtectedPage)).AsHtmlDocument();
        var stylesheet = page.DocumentNode.SelectSingleNode("//link[@rel='stylesheet']").ShouldNotBeNull().GetAttributeValue("href", "");

        clock.Shift = TimeSpan.FromSeconds(10);

        var asset = await session.GetAsync("/" + stylesheet.TrimStart('/'));
        asset.StatusCode.ShouldBe(HttpStatusCode.OK);
        asset.Headers.Contains("Set-Cookie").ShouldBeFalse();
        (asset.Headers.CacheControl?.NoStore ?? false).ShouldBeFalse();

        // Интервал действительно истёк: обычная страница cookie перевыпускает
        (await session.GetAsync(ProtectedPage)).Headers.GetValues("Set-Cookie")
            .ShouldContain(cookie => cookie.Contains("Identity.Application"));
    }

    private WebApplicationFactory<Program> CreateHost(TimeProvider stampClock)
        => factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.Configure<SecurityStampValidatorOptions>(options => options.TimeProvider = stampClock)));

    private static async Task CreateUserAsync(WebApplicationFactory<Program> host, string email)
    {
        using var scope = host.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<JoinUserManager>();
        (await userManager.CreateAsync(new JoinIdentityUser { UserName = email }, Password)).Succeeded.ShouldBeTrue();
        var user = (await userManager.FindByNameAsync(email)).ShouldNotBeNull();
        var token = await userManager.GenerateEmailConfirmationTokenAsync(user);
        (await userManager.ConfirmEmailAsync(user, token)).Succeeded.ShouldBeTrue();
    }

    private static async Task<HttpClient> LoginAsync(WebApplicationFactory<Program> host, string email)
    {
        var client = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var doc = await (await client.GetAsync("/Account/Login")).AsHtmlDocument();
        var fields = doc.GetFormFields();
        fields.Fill("Input.Email", email);
        fields.Fill("Input.Password", Password);
        await client.PostAsync(doc.GetFormAction("/Account/Login"), new FormUrlEncodedContent(fields));

        (await client.GetAsync(ProtectedPage)).StatusCode.ShouldBe(HttpStatusCode.OK);
        return client;
    }

    private static async Task ChangePasswordAsync(HttpClient client)
    {
        var doc = await (await client.GetAsync(ProtectedPage)).AsHtmlDocument();
        var fields = doc.GetFormFields();
        fields.Fill("Input.OldPassword", Password);
        fields.Fill("Input.NewPassword", NewPassword);
        fields.Fill("Input.ConfirmPassword", NewPassword);
        var response = await client.PostAsync(doc.GetFormAction(ProtectedPage), new FormUrlEncodedContent(fields));

        // Успех — редирект с сообщением, ошибка показывается на той же странице
        response.StatusCode.ShouldBe(HttpStatusCode.Found);
    }

    /// <summary>Часы только для проверки штампа: сдвигаем их вместо ожидания.</summary>
    private sealed class ShiftedClock : TimeProvider
    {
        public TimeSpan Shift { get; set; }

        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + Shift;
    }
}
