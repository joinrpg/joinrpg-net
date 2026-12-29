using JoinRpg.Portal.Controllers;

namespace JoinRpg.Portal.Test.UriRouting;

/// <summary>Страница сюжета открывается по короткому адресу и по прежнему <c>…/edit?plotFolderId=</c>.</summary>
public class PlotPageRouteTests(RouteProbeFixture fixture) : IClassFixture<RouteProbeFixture>
{
    [Theory]
    [InlineData("/1620/plots/17")]
    [InlineData("/1620/plots/17/")]
    [InlineData("/1620/plots/edit?plotFolderId=17")]
    [InlineData("/1620/plots/Edit?PlotFolderId=17")]
    public async Task PlotPageShouldBeAvailable(string path)
    {
        var outcome = await fixture.ProbeAsync(new Uri(path, UriKind.Relative), HttpMethod.Get);

        outcome.ShouldResolveTo(
            ExpectedEndpoint.ActionOf<PlotController>(nameof(PlotController.Edit)),
            new { projectId = 1620, plotFolderId = 17 });
    }
}
