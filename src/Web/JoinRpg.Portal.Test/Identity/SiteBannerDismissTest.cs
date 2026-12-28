using Joinrpg.Web.Identity.SiteBanners;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.PrimitiveTypes.Users;
using JoinRpg.Common.WebInfrastructure;
using JoinRpg.Data.Interfaces;
using JoinRpg.DomainTypes.SiteBanners;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace JoinRpg.Portal.Test.Identity;

/// <summary>
/// Показ и закрытие баннера сайта (ADR034): закрытый баннер не возвращается, а новый видят все.
/// </summary>
public class SiteBannerDismissTest
{
    private const string ProdMain = "joinrpg.ru";
    private const string ProdId = "id.joinrpg.ru";

    private readonly FakeRepository repository = new() { Last = new(Banner(5), ForMasters: null) };
    private readonly SiteBannerSource source;

    public SiteBannerDismissTest()
        => source = new ServiceCollection()
            .AddLogging()
            .AddJoinSiteBanner()
            .AddSingleton<ISiteBannerRepository>(repository)
            .BuildServiceProvider()
            .GetRequiredService<SiteBannerSource>();

    [Theory]
    [InlineData(5, true)]
    [InlineData(4, true)]
    [InlineData(6, false)]
    public async Task Dismissed_HidesThisAndOlder_ButNotNewer(int bannerId, bool dismissed)
    {
        var dismissal = Dismissal(ProdMain, ProdId);
        var cookie = await Dismiss(dismissal, 5);

        IsDismissed(dismissal, cookie, bannerId).ShouldBe(dismissed);
    }

    [Fact]
    public async Task OldTab_DoesNotBringNewerBannerBack()
    {
        var dismissal = Dismissal(ProdMain, ProdId);
        var cookie = await Dismiss(dismissal, 5);

        cookie = await Dismiss(dismissal, 3, cookie);

        IsDismissed(dismissal, cookie, 5).ShouldBeTrue();
    }

    // Чужой сайт мог бы одним запросом скрыть все будущие объявления
    [Theory]
    [InlineData(6)]
    [InlineData(int.MaxValue)]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task UnknownBanner_CantBeDismissed(int bannerId)
        => (await Dismiss(Dismissal(ProdMain, ProdId), bannerId)).ShouldBeNull();

    [Theory]
    [InlineData("cross-site", false)]
    [InlineData("same-origin", true)]
    [InlineData(null, true)] // старый браузер заголовок не шлёт
    public async Task ForgedFromOtherSite_DoesNotTouchCookie(string? fetchSite, bool cookieIsSet)
    {
        var context = Context(ProdMain);
        context.Request.Headers["Sec-Fetch-Site"] = fetchSite;

        _ = await SiteBannerEndpoints.Dismiss(5, context, source, Dismissal(ProdMain, ProdId));

        context.Response.Headers.ContainsKey("Set-Cookie").ShouldBe(cookieIsSet);
    }

    // Публикацию уже увидела другая реплика, а в кеше этой — прежний баннер
    [Fact]
    public async Task BannerNewerThanCache_IsReloadedAndDismissed()
    {
        _ = await source.GetLast();
        repository.Last = new(Banner(6), ForMasters: null);

        var dismissal = Dismissal(ProdMain, ProdId);
        var cookie = await Dismiss(dismissal, 6);

        IsDismissed(dismissal, cookie, 6).ShouldBeTrue();
    }

    [Theory]
    [InlineData(false, 5)]
    [InlineData(true, 6)]
    public void MastersBanner_IsShownFirst_OnMasterPageOnly(bool isMasterPage, int shown)
        => GetShown(new(Banner(5), Banner(6, mastersOnly: true)), isMasterPage, cookie: null).ShouldBe(shown);

    [Fact]
    public void WithdrawnMastersBanner_GivesWayToEveryoneBanner()
        => GetShown(new(Banner(5), Banner(6, mastersOnly: true, withdrawn: true)), isMasterPage: true, cookie: null).ShouldBe(5);

    // Id у аудиторий общие: с одной cookie закрытие мастерского 6 скрыло бы и общий 5
    [Fact]
    public async Task DismissedMastersBanner_GivesWayToEveryoneBanner()
    {
        var last = repository.Last = new(Banner(5), Banner(6, mastersOnly: true));

        var cookie = await Dismiss(Dismissal(ProdMain, ProdId), 6, mastersOnly: true);

        GetShown(last, isMasterPage: true, cookie).ShouldBe(5);
        GetShown(last, isMasterPage: false, cookie).ShouldBe(5);
    }

    [Fact]
    public async Task DismissedEveryoneBanner_DoesNotHideOlderMastersBanner()
    {
        var last = repository.Last = new(Banner(5), Banner(4, mastersOnly: true));

        var cookie = await Dismiss(Dismissal(ProdMain, ProdId), 5);

        GetShown(last, isMasterPage: true, cookie).ShouldBe(4);
        GetShown(last, isMasterPage: false, cookie).ShouldBeNull();
    }

    // Крестик должен закрывать именно тот баннер, на котором стоит
    [Theory]
    [InlineData(false, "/site-banner/dismiss?bannerId=5")]
    [InlineData(true, "/site-banner/dismiss?bannerId=5&mastersOnly=true")]
    public void DismissAction_NamesAudience(bool mastersOnly, string expected)
        => SiteBannerEndpoints.GetDismissAction(Context(ProdMain).Request, Banner(5, mastersOnly)).ShouldBe(expected);

    [Theory]
    [InlineData(ProdMain, ProdId, ProdMain, ProdMain)]
    [InlineData(ProdMain, ProdId, ProdId, ProdMain)]
    [InlineData(ProdMain, ProdId, "10.0.0.1", null)]
    [InlineData("dev.joinrpg.ru", "devid.joinrpg.ru", "devid.joinrpg.ru", null)]
    [InlineData("localhost:5001", "localhost:7293", "localhost:5001", null)]
    public async Task CookieDomain_SharedOnlyWhenIdPortalIsSubdomain(string mainHost, string idHost, string requestHost, string? domain)
    {
        var context = await Send(Dismissal(mainHost, idHost), 5, requestHost: requestHost);

        var cookie = context.Response.GetTypedHeaders().SetCookie.ShouldHaveSingleItem();
        cookie.Domain.Value.ShouldBe(domain);
        cookie.HttpOnly.ShouldBeTrue();
        cookie.MaxAge.ShouldBe(TimeSpan.FromDays(400));
    }

    // Cookie прода с Domain=joinrpg.ru приходит и на dev.joinrpg.ru, а id баннеров там свои
    [Fact]
    public async Task ProdCookie_DoesNotHideDevBanner()
    {
        var cookie = await Dismiss(Dismissal(ProdMain, ProdId), 5);

        IsDismissed(Dismissal("dev.joinrpg.ru", "devid.joinrpg.ru"), cookie, 5).ShouldBeFalse();
    }

    [Theory]
    [InlineData("https://joinrpg.ru/1/roles?a=b", "/1/roles?a=b")]
    [InlineData("https://evil.example/1", "/")]
    [InlineData("https://joinrpg.ru//evil.example", "/")]
    [InlineData(null, "/")]
    public async Task WithoutScript_ReturnsToSamePageOfThisHostOnly(string? referer, string expected)
    {
        var context = Context(ProdMain);
        context.Request.Headers.Referer = referer;

        var result = await SiteBannerEndpoints.Dismiss(5, context, source, Dismissal(ProdMain, ProdId));

        result.Url.ShouldBe(expected);
    }

    [Fact]
    public async Task DatabaseFailure_MeansNoBanner_AndIsNotRetriedOnEveryPage()
    {
        repository.Failure = new InvalidOperationException("База недоступна");

        (await source.GetLast()).ShouldBe(LastSiteBanners.None);
        (await source.GetLast()).ShouldBe(LastSiteBanners.None);

        repository.Reads.ShouldBe(1);
    }

    /// <returns>Id показанного баннера.</returns>
    private static int? GetShown(LastSiteBanners last, bool isMasterPage, string? cookie)
    {
        var dismissal = Dismissal(ProdMain, ProdId);
        var request = Context(ProdMain, cookie).Request;
        return last.GetCurrent(isMasterPage).FirstOrDefault(b => !dismissal.IsDismissed(request, b))?.BannerId.Value;
    }

    private async Task<string?> Dismiss(SiteBannerDismissal dismissal, int bannerId, string? cookie = null, bool mastersOnly = false)
    {
        var context = await Send(dismissal, bannerId, cookie, mastersOnly: mastersOnly);
        return context.Response.GetTypedHeaders().SetCookie.SingleOrDefault() is { } set ? $"{set.Name}={set.Value}" : null;
    }

    private async Task<HttpContext> Send(SiteBannerDismissal dismissal, int bannerId, string? cookie = null, string requestHost = ProdMain,
        bool mastersOnly = false)
    {
        var context = Context(requestHost, cookie);
        _ = await SiteBannerEndpoints.Dismiss(bannerId, context, source, dismissal, mastersOnly);
        return context;
    }

    private static bool IsDismissed(SiteBannerDismissal dismissal, string? cookie, int bannerId)
        => dismissal.IsDismissed(Context(ProdMain, cookie).Request, Banner(bannerId));

    private static DefaultHttpContext Context(string host, string? cookie = null)
    {
        var context = new DefaultHttpContext();
        context.Request.Scheme = "https";
        context.Request.Host = new HostString(host);
        context.Request.Headers.Cookie = cookie;
        return context;
    }

    private static SiteBannerDismissal Dismissal(string mainHost, string idHost) => new(Options.Create(new JoinRpgHostNamesOptions
    {
        MainHost = mainHost,
        IdHost = idHost,
        KogdaIgraHost = "",
        RatingHost = "",
    }));

    private static SiteBannerInfo Banner(int id, bool mastersOnly = false, bool withdrawn = false) => new(
        new SiteBannerIdentification(id), new MarkdownString("Текст"), mastersOnly, DateTimeOffset.UtcNow,
        new UserInfoHeader(new UserIdentification(1), new UserDisplayName("Админ", null), Avatar: null),
        withdrawn ? DateTimeOffset.UtcNow : null);

    private sealed class FakeRepository : ISiteBannerRepository
    {
        public LastSiteBanners Last { get; set; } = LastSiteBanners.None;
        public Exception? Failure { get; set; }
        public int Reads { get; private set; }

        public Task<LastSiteBanners> GetLast()
        {
            Reads++;
            return Failure is null ? Task.FromResult(Last) : throw Failure;
        }

        public Task<IReadOnlyCollection<SiteBannerInfo>> GetLatest(int countPerAudience) => throw new NotSupportedException();
    }
}
