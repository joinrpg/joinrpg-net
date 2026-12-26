using JoinRpg.Portal.Controllers;

namespace JoinRpg.Portal.Test.UriRouting;

/// <summary>
/// Страница заявки открывается по короткому адресу и по прежнему <c>…/edit</c>. Форма полей отправляется
/// на адрес открытой страницы, поэтому оба адреса обязаны принимать и POST.
/// </summary>
public class ClaimPageRouteTests(RouteProbeFixture fixture) : IClassFixture<RouteProbeFixture>
{
    [Theory]
    [InlineData("/1620/claim/4242", "GET")]
    [InlineData("/1620/claim/4242/", "GET")]
    [InlineData("/1620/claim/4242/edit", "GET")]
    [InlineData("/1620/claim/4242", "POST")]
    [InlineData("/1620/claim/4242/edit", "POST")]
    public async Task ClaimPageShouldBeAvailable(string path, string method)
    {
        var outcome = await fixture.ProbeAsync(new Uri(path, UriKind.Relative), new HttpMethod(method));

        outcome.ShouldResolveTo(
            ExpectedEndpoint.ActionOf<ClaimController>(nameof(ClaimController.Edit)),
            new { projectId = 1620, claimId = 4242 });
    }

    /// <summary>Короткий адрес заявки не должен перехватывать отправку новой заявки.</summary>
    [Fact]
    public async Task AddClaimShouldNotBeTreatedAsClaimId()
    {
        var outcome = await fixture.ProbeAsync(new Uri("/1620/claim/add", UriKind.Relative), HttpMethod.Post);

        outcome.ShouldResolveTo(ExpectedEndpoint.ActionOf<ClaimController>(nameof(ClaimController.Add)));
    }
}
