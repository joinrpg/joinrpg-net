using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Interfaces;
using JoinRpg.Portal.Controllers;
using JoinRpg.Services.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace JoinRpg.Portal.Test.UriRouting;

/// <summary>
/// Ветки <see cref="IUriService.GetUri(ILinkable)"/>, которые уже делегируют общему локатору (ADR032),
/// проверяются тем же роутингом, что и сами локаторы: тест покрытия методов интерфейсов ветки switch
/// по <see cref="LinkType"/> не видит.
/// </summary>
public class UriServiceLinkableRouteTests(RouteProbeFixture fixture) : IClassFixture<RouteProbeFixture>
{
    private sealed record TestLinkable(LinkType LinkType, string? Identification, int? ProjectId) : ILinkable;

    [Fact]
    public async Task CommentLinkShouldResolveToCommentRedirect()
    {
        var uri = fixture.ServerServices.GetRequiredService<IUriService>()
            .GetUri(new TestLinkable(LinkType.Comment, "271828", 1620));

        var outcome = await fixture.ProbeAsync(uri, HttpMethod.Get);

        outcome.ShouldResolveTo(
            ExpectedEndpoint.ActionOf<DiscussionRedirectController>(nameof(DiscussionRedirectController.ToComment)),
            new { projectId = 1620, commentId = 271828 });
    }
}
