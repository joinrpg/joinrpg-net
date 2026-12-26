using System.Net;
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

    private async Task Publish(string text)
    {
        using var scope = factory.Services.CreateScope();
        var adminId = await TestUserProjectHelpers.CreateTestUserAsync(scope.ServiceProvider);
        var db = scope.ServiceProvider.GetRequiredService<MyDbContext>();
        _ = db.Set<SiteBannerEntity>().Add(new SiteBannerEntity { Text = text, CreatedAt = DateTime.UtcNow, CreatedById = adminId.Value });
        _ = await db.SaveChangesAsync();
    }
}
