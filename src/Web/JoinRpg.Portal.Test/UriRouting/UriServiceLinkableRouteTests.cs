using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Interfaces;
using JoinRpg.Portal.Controllers;
using JoinRpg.Portal.Controllers.Money;
using JoinRpg.Services.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace JoinRpg.Portal.Test.UriRouting;

/// <summary>
/// Ветки <see cref="IUriService.GetUri(ILinkable)"/> проверяются тем же роутингом, что и сами локаторы
/// (ADR032): тест покрытия методов интерфейсов ветки switch по <see cref="LinkType"/> не видит, поэтому
/// здесь — случай на каждое значение <see cref="LinkType"/>.
/// </summary>
public class UriServiceLinkableRouteTests(RouteProbeFixture fixture) : IClassFixture<RouteProbeFixture>
{
    private sealed record TestLinkable(LinkType LinkType, string? Identification, int? ProjectId) : ILinkable;

    // Так их создаёт PaymentsService: Identification пустой, заявка и операция — отдельными свойствами.
    private sealed record TestPaymentLinkable(LinkType LinkType, int? ProjectId, int ClaimId, int OperationId) : ILinkablePayment
    {
        public string? Identification => string.Empty;
    }

    /// <param name="PathAndQuery">
    /// Точный текст ссылки — только для адресов возврата из банка: они уходят в банк, и ошибку в них
    /// увидят только плательщики, поэтому текст закреплён побайтно с прежней (на <c>LinkGenerator</c>).
    /// </param>
    private sealed record LinkableCase(
        ILinkable Linkable,
        ExpectedEndpoint Expected,
        object Values,
        HttpMethod? Method = null,
        string? PathAndQuery = null);

    private static readonly LinkableCase[] Cases =
    [
        new(new TestLinkable(LinkType.ResultUser, "512", null),
            ExpectedEndpoint.ActionOf<UserController>(nameof(UserController.Details)),
            new { userId = 512 }),
        new(new TestLinkable(LinkType.ResultCharacterGroup, "43014", 1620),
            ExpectedEndpoint.ActionOf<GameGroupsController>(nameof(GameGroupsController.Details)),
            new { projectId = 1620, characterGroupId = 43014 }),
        new(new TestLinkable(LinkType.ResultCharacter, "999", 1620),
            ExpectedEndpoint.ActionOf<CharacterController>(nameof(CharacterController.Details)),
            new { projectId = 1620, characterId = 999 }),
        new(new TestLinkable(LinkType.Claim, "4242", 1620),
            ExpectedEndpoint.ActionOf<ClaimController>(nameof(ClaimController.Edit)),
            new { projectId = 1620, claimId = 4242 }),
        new(new TestLinkable(LinkType.Plot, "17", 1620),
            ExpectedEndpoint.ActionOf<PlotController>(nameof(PlotController.Edit)),
            new { projectId = 1620, plotFolderId = 17 }),
        new(new TestLinkable(LinkType.Comment, "271828", 1620),
            ExpectedEndpoint.ActionOf<DiscussionRedirectController>(nameof(DiscussionRedirectController.ToComment)),
            new { projectId = 1620, commentId = 271828 }),
        new(new TestLinkable(LinkType.Project, null, 1620),
            ExpectedEndpoint.ActionOf<GameController>(nameof(GameController.Details)),
            new { projectId = 1620 }),
        new(new TestLinkable(LinkType.CommentDiscussion, "5150", 1620),
            ExpectedEndpoint.ActionOf<DiscussionRedirectController>(nameof(DiscussionRedirectController.ToDiscussion)),
            new { projectId = 1620, commentDiscussionId = 5150 }),
        new(new TestPaymentLinkable(LinkType.PaymentSuccess, 1620, 4242, 0),
            ExpectedEndpoint.ActionOf<PaymentsController>(nameof(PaymentsController.ClaimPaymentSuccess)),
            new { projectId = 1620, claimId = 4242 },
            HttpMethod.Post,
            "/payments/claimpaymentsuccess?projectId=1620&claimId=4242"),
        new(new TestPaymentLinkable(LinkType.PaymentFail, 1620, 4242, 0),
            ExpectedEndpoint.ActionOf<PaymentsController>(nameof(PaymentsController.ClaimPaymentFail)),
            new { projectId = 1620, claimId = 4242 },
            HttpMethod.Post,
            "/payments/claimpaymentfail?projectId=1620&claimId=4242"),
        new(new TestPaymentLinkable(LinkType.PaymentUpdate, 1620, 4242, 31337),
            ExpectedEndpoint.ActionOf<PaymentsController>(nameof(PaymentsController.UpdateClaimPayment)),
            new { projectId = 1620, claimId = 4242, orderId = 31337 },
            PathAndQuery: "/payments/updateclaimpayment?projectId=1620&claimId=4242&orderId=31337"),
    ];

    public static TheoryData<LinkType> LinkTypes() => [.. Enum.GetValues<LinkType>()];

    [Theory]
    [MemberData(nameof(LinkTypes))]
    public async Task LinkableShouldResolveToExpectedEndpoint(LinkType linkType)
    {
        var @case = Cases.SingleOrDefault(c => c.Linkable.LinkType == linkType);
        _ = @case.ShouldNotBeNull($"Нет случая для LinkType.{linkType} — добавь его в {nameof(Cases)}");

        var uri = fixture.ServerServices.GetRequiredService<IUriService>().GetUri(@case.Linkable);

        uri.IsAbsoluteUri.ShouldBeTrue();
        var outcome = await fixture.ProbeAsync(uri, @case.Method ?? HttpMethod.Get);
        outcome.ShouldResolveTo(@case.Expected, @case.Values);
        uri.ShouldHaveFragment("");
        if (@case.PathAndQuery is { } pathAndQuery)
        {
            uri.PathAndQuery.ShouldBe(pathAndQuery);
        }
    }

    [Theory]
    [InlineData(LinkType.PaymentSuccess)]
    [InlineData(LinkType.PaymentFail)]
    [InlineData(LinkType.PaymentUpdate)]
    public void PaymentLinkWithoutClaimShouldThrow(LinkType linkType)
        => Should.Throw<ArgumentOutOfRangeException>(
            () => fixture.ServerServices.GetRequiredService<IUriService>().GetUri(new TestLinkable(linkType, "", 1620)));
}
