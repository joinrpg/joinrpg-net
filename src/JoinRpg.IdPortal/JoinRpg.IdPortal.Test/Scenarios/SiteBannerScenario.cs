using System.Net;
using Joinrpg.Web.Identity.SiteBanners;
using JoinRpg.Dal.Impl;
using JoinRpg.DataModel;

namespace JoinRpg.IdPortal.Test.Scenarios;

/// <summary>
/// Баннер сайта (ADR034) на живой странице: опубликованный виден, закрытый крестиком больше не показывается.
/// </summary>
[Collection("IdPortal")]
public class SiteBannerScenario(IdPortalApplicationFactory factory)
{
    private const string Text = "Ночью работы на сервере";
    private const string Markdown = "**Ночью** работы на сервере";

    [Fact]
    public async Task PublishedBanner_IsShown_UntilDismissed()
    {
        var banner = await Publish();
        try
        {
            var client = factory.CreateClient();
            var page = await (await client.GetAsync("/Account/Login")).AsHtmlDocument();
            BannerText(page).ShouldBe(Text);
            page.DocumentNode.SelectSingleNode("//div[@class='join-site-banner']//strong").ShouldNotBeNull("markdown не отрендерен");

            // Отправка формы крестика, как в браузере без JS: ответ возвращает на ту же страницу
            var action = page.DocumentNode.SelectSingleNode("//form[@data-join-site-banner-dismiss]").ShouldNotBeNull().GetAttributeValue("action", "");
            var request = new HttpRequestMessage(HttpMethod.Post, action);
            request.Headers.Referrer = new Uri(client.BaseAddress!, "/Account/Login");
            var response = await client.SendAsync(request);

            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            response.RequestMessage!.RequestUri!.AbsolutePath.ShouldBe("/Account/Login");
            BannerText(await response.AsHtmlDocument()).ShouldBeNull();

            // У другого посетителя баннер остаётся
            var otherPage = await (await factory.CreateClient().GetAsync("/Account/Login")).AsHtmlDocument();
            BannerText(otherPage).ShouldBe(Text);
        }
        finally
        {
            await Withdraw(banner);
        }
    }

    private static string? BannerText(HtmlAgilityPack.HtmlDocument page)
        => page.DocumentNode.SelectSingleNode("//div[@class='join-site-banner']") is { } banner
            ? WebUtility.HtmlDecode(banner.InnerText).Trim()
            : null;

    private async Task<int> Publish()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MyDbContext>();
        var admin = db.Set<User>().First(u => u.Email == IdPortalApplicationFactory.TestAdminEmail);
        var banner = db.Set<SiteBannerEntity>().Add(new SiteBannerEntity { Text = Markdown, CreatedAt = DateTime.UtcNow, CreatedById = admin.UserId });
        _ = await db.SaveChangesAsync();
        _ = await factory.Services.GetRequiredService<SiteBannerSource>().Reload();
        return banner.SiteBannerId;
    }

    // Хост общий на всю коллекцию: оставленный баннер попал бы на страницы других тестов
    private async Task Withdraw(int bannerId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MyDbContext>();
        var banner = await db.Set<SiteBannerEntity>().FindAsync(bannerId);
        banner.WithdrawnAt = DateTime.UtcNow;
        _ = await db.SaveChangesAsync();
        _ = await factory.Services.GetRequiredService<SiteBannerSource>().Reload();
    }
}
