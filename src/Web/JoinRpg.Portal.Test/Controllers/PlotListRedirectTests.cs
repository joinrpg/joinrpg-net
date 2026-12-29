using JoinRpg.DomainTypes;
using JoinRpg.Portal.Controllers;
using Microsoft.AspNetCore.Mvc;

namespace JoinRpg.Portal.Test.Controllers;

/// <summary>
/// Старые адреса списка сюжетов — 301 на /plots. Браузер их кеширует, поэтому адрес закреплён целиком.
/// </summary>
public class PlotListRedirectTests
{
    private static readonly ProjectIdentification ProjectId = new(1620);

    // До базы редиректы не доходят, поэтому остальные зависимости не нужны.
    private static readonly PlotListController Controller =
        new(null!, null!, null!, null!, null!, null!, FixedBaseUriProvider.Locator());

    [Fact]
    public void Index() => ShouldRedirect(Controller.LegacyIndex(ProjectId), "/1620/plots");

    [Fact]
    public void InWork() => ShouldRedirect(Controller.InWork(ProjectId), "/1620/plots?status=InWork");

    [Fact]
    public void Ready() => ShouldRedirect(Controller.Ready(ProjectId), "/1620/plots?status=Ready");

    private static void ShouldRedirect(ActionResult result, string pathAndQuery)
    {
        var redirect = result.ShouldBeOfType<RedirectResult>();
        redirect.Permanent.ShouldBeTrue();
        new Uri(redirect.Url).PathAndQuery.ShouldBe(pathAndQuery);
    }
}
