using JoinRpg.Common.PrimitiveTypes.Users;
using JoinRpg.Data.Interfaces;
using JoinRpg.DomainTypes.SiteBanners;
using JoinRpg.Web.AdminTools.SiteBanners;
using JoinRpg.WebPortal.Managers.AdminTools;

namespace JoinRpg.WebPortal.Managers.Test.AdminTools;

/// <summary>
/// Какой баннер показан в админке текущим (ADR034).
/// </summary>
public class SiteBannerViewServiceTest
{
    [Fact]
    public async Task LastNotWithdrawn_IsCurrent()
        => (await GetCurrentIds(Banner(2), Banner(1))).ShouldBe([2]);

    [Fact]
    public async Task LastWithdrawn_PreviousDoesNotBecomeCurrent()
        => (await GetCurrentIds(Banner(2, withdrawn: true), Banner(1))).ShouldBeEmpty();

    [Fact]
    public async Task EachAudience_HasItsOwnCurrent()
        => (await GetCurrentIds(Banner(4, mastersOnly: true), Banner(3, mastersOnly: true), Banner(2), Banner(1))).ShouldBe([4, 2]);

    [Fact]
    public async Task WithdrawnForMasters_DoesNotAffectEveryone()
        => (await GetCurrentIds(Banner(3, withdrawn: true, mastersOnly: true), Banner(2, mastersOnly: true), Banner(1))).ShouldBe([1]);

    // Модель едет в остров по JSON: round-trip ловит то, что сломалось бы только в браузере
    [Fact]
    public async Task Markdown_IsRenderedAndSanitized_SourceIsKeptForEditing()
    {
        const string source = "**Работы** <script>alert(1)</script> https://joinrpg.ru/drp";

        var banner = JsonRoundTrip.Ensure((await GetLatest(Banner(1, text: source))).ToList()).ShouldHaveSingleItem();

        banner.Text.ShouldBe(source);
        banner.TextHtml.ShouldContain("<strong>Работы</strong>");
        banner.TextHtml.ShouldContain("href=\"https://joinrpg.ru/drp\"");
        banner.TextHtml.ShouldNotContain("<script");
    }

    private static async Task<IEnumerable<int>> GetCurrentIds(params SiteBannerInfo[] newestFirst)
        => (await GetLatest(newestFirst)).Where(b => b.IsCurrent).Select(b => b.BannerId.Value);

    private static Task<IReadOnlyList<SiteBannerViewModel>> GetLatest(params SiteBannerInfo[] newestFirst)
        => new SiteBannerViewService(new FakeRepository(newestFirst), service: null!).GetLatest();

    private static SiteBannerInfo Banner(int id, bool withdrawn = false, string text = "Текст", bool mastersOnly = false) => new(
        new SiteBannerIdentification(id), new MarkdownString(text), mastersOnly, DateTimeOffset.UtcNow,
        new UserInfoHeader(new UserIdentification(1), new UserDisplayName("Админ", null), Avatar: null),
        withdrawn ? DateTimeOffset.UtcNow : null);

    private sealed class FakeRepository(IReadOnlyCollection<SiteBannerInfo> banners) : ISiteBannerRepository
    {
        public Task<IReadOnlyCollection<SiteBannerInfo>> GetLatest(int countPerAudience) => Task.FromResult(banners);
        public Task<LastSiteBanners> GetLast() => throw new NotSupportedException();
    }
}
