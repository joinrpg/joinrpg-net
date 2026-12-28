using System.Net;
using Joinrpg.Web.Identity.SiteBanners;
using JoinRpg.Dal.Impl;
using JoinRpg.DataModel;
using JoinRpg.IntegrationTest.TestInfrastructure;

namespace JoinRpg.IntegrationTest.Scenarios;

/// <summary>
/// Баннер сайта (ADR034) подключён к layout и конвейеру Portal: виден анониму, после крестика не возвращается.
/// Подробности закрытия — в SiteBannerDismissTest, то же для IdPortal — в его SiteBannerScenario.
/// </summary>
public class SiteBannerScenario(JoinApplicationFactory factory) : IClassFixture<JoinApplicationFactory>
{
    [Fact]
    public async Task PublishedBanner_IsShown_UntilDismissed()
    {
        await Publish("**Ночью** работы на сервере");
        var client = factory.CreateClient();

        var page = await (await client.GetAsync("/about")).AsHtmlDocument();
        page.DocumentNode.SelectSingleNode("//div[@class='join-site-banner']//strong").ShouldNotBeNull();
        var action = page.DocumentNode.SelectSingleNode("//form[@data-join-site-banner-dismiss]").ShouldNotBeNull().GetAttributeValue("action", "");

        // Как в браузере без JS: ответ возвращает на ту же страницу
        var request = new HttpRequestMessage(HttpMethod.Post, action);
        request.Headers.Referrer = new Uri(client.BaseAddress!, "/about");
        var response = await client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.RequestMessage!.RequestUri!.AbsolutePath.ShouldBe("/about");
        (await response.AsHtmlDocument()).DocumentNode.SelectSingleNode("//div[@class='join-site-banner']").ShouldBeNull();
    }

    [Fact]
    public async Task MastersBanner_IsShown_OnlyOnPagesOfOwnProject()
    {
        const string everyone = "Объявление для всех";
        const string masters = "Объявление для мастеров";
        await Publish(everyone);
        await Publish(masters, mastersOnly: true);

        string email;
        string projectPage;
        using (var scope = factory.Services.CreateScope())
        {
            (var masterId, email) = await TestUserProjectHelpers.CreateTestUserWithEmailAsync(scope.ServiceProvider);
            var projectId = await TestUserProjectHelpers.CreateProjectAsync(scope.ServiceProvider, masterId);
            projectPage = $"/{projectId.Value}/home";
        }
        var master = await TestUserProjectHelpers.CreateAuthenticatedClientAsync(factory.CreateClient(), email);

        (await GetBannerText(factory.CreateClient(), projectPage)).ShouldBe(everyone);
        (await GetBannerText(master, "/about")).ShouldBe(everyone);

        var page = await (await master.GetAsync(projectPage)).AsHtmlDocument();
        BannerText(page).ShouldBe(masters);

        // Закрытый баннер для мастеров уступает место общему
        var form = page.DocumentNode.SelectSingleNode("//form[@data-join-site-banner-dismiss]").ShouldNotBeNull();
        var action = WebUtility.HtmlDecode(form.GetAttributeValue("action", ""));
        _ = await master.PostAsync(action, content: null);
        (await GetBannerText(master, projectPage)).ShouldBe(everyone);
    }

    private static async Task<string?> GetBannerText(HttpClient client, string uri)
        => BannerText(await (await client.GetAsync(uri)).AsHtmlDocument());

    private static string? BannerText(HtmlAgilityPack.HtmlDocument page)
        => page.DocumentNode.SelectSingleNode("//div[@class='join-site-banner']") is { } banner
            ? WebUtility.HtmlDecode(banner.InnerText).Trim()
            : null;

    private async Task Publish(string text, bool mastersOnly = false)
    {
        using var scope = factory.Services.CreateScope();
        var adminId = await TestUserProjectHelpers.CreateTestUserAsync(scope.ServiceProvider);
        var db = scope.ServiceProvider.GetRequiredService<MyDbContext>();
        _ = db.Set<SiteBannerEntity>().Add(new SiteBannerEntity
        {
            Text = text,
            MastersOnly = mastersOnly,
            CreatedAt = DateTime.UtcNow,
            CreatedById = adminId.Value,
        });
        _ = await db.SaveChangesAsync();
        // Хост общий на класс: в кеше мог остаться баннер соседнего теста
        _ = await factory.Services.GetRequiredService<SiteBannerSource>().Reload();
    }
}
