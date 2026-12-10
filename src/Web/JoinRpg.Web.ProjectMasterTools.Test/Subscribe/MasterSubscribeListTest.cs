using Bunit;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.WebComponents;
using JoinRpg.DomainTypes;
using JoinRpg.Web.ProjectMasterTools.Subscribe;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Xunit;

namespace JoinRpg.Web.ProjectMasterTools.Test.Subscribe;

public class MasterSubscribeListTest : BunitContext
{
    private static readonly ProjectIdentification ProjectId = new(123);
    private static readonly UserIdentification MasterId = new(42);

    private readonly FakeGameSubscribeClient client = new();

    public MasterSubscribeListTest()
    {
        Services.AddSingleton<IGameSubscribeClient>(client);
        Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        // После регистрации сервисов: SetRendererInfo уже читает контейнер.
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
    }

    [Fact]
    public void ShouldShowServerRefusalAndRestoreRowWhenRemoveRefused()
    {
        client.FailWith = new ServerProblemException("Проект заблокирован, изменения запрещены");
        var cut = RenderWithOneSubscription();

        cut.Find(UnsubscribeGryffindor).Click();

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Проект заблокирован, изменения запрещены"));
        cut.FindAll("li.join-item-list-panel__item").Count(r => r.TextContent.Contains("Гриффиндор")).ShouldBe(1);
    }

    [Fact]
    public void ShouldShowGenericTextAndRestoreRowWhenRemoveFailsUnexpectedly()
    {
        client.FailWith = new HttpRequestException("Response status code does not indicate success: 502 (Bad Gateway).");
        var cut = RenderWithOneSubscription();

        cut.Find(UnsubscribeGryffindor).Click();

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Не удалось отписаться"));
        cut.Markup.ShouldNotContain("Bad Gateway");
        cut.FindAll("li.join-item-list-panel__item").Count(r => r.TextContent.Contains("Гриффиндор")).ShouldBe(1);
    }

    [Fact]
    public void ShouldRemoveRowWhenUnsubscribed()
    {
        var cut = RenderWithOneSubscription();

        cut.Find(UnsubscribeGryffindor).Click();

        cut.WaitForAssertion(() => cut.Markup.ShouldNotContain("Гриффиндор"));
    }

    [Fact]
    public void ShouldShowAutomaticSubscriptionsWithoutUnsubscribe()
    {
        var cut = RenderWithOneSubscription(paymentTypeNames: ["Наличными"]);

        var rows = cut.FindAll("li.join-item-list-panel__item");
        rows.Count.ShouldBe(3);
        rows.Single(r => r.TextContent.Contains("Взносы/Наличными")).QuerySelector("button").ShouldBeNull();
        rows.Single(r => r.TextContent.Contains("Заявки, за которые ответственен")).QuerySelector("button").ShouldBeNull();
    }

    [Fact]
    public void ShouldExplainReadOnlyAndHideActionsWhenChangesNotAllowed()
    {
        var cut = RenderWithOneSubscription(allowChanges: false);

        cut.Markup.ShouldContain("Только просмотр");
        cut.FindAll("button").ShouldBeEmpty();
        cut.FindAll("li.join-item-list-panel__item").Count.ShouldBe(2);
    }

    [Fact]
    public void ShouldRemoveRowWhenPaymentTypeNamesRepeat()
    {
        // Названия методов оплаты не уникальны; повторяющийся @key уронил бы перерисовку.
        var cut = RenderWithOneSubscription(paymentTypeNames: ["Перевод", "Перевод"]);

        cut.Find(UnsubscribeGryffindor).Click();

        cut.WaitForAssertion(() => cut.FindAll("li.join-item-list-panel__item").Count.ShouldBe(3));
    }

    private const string UnsubscribeGryffindor = "button[aria-label='Отписаться от «Гриффиндор»']";

    private IRenderedComponent<MasterSubscribeList> RenderWithOneSubscription(bool allowChanges = true, string[]? paymentTypeNames = null)
    {
        var model = new SubscribeListViewModel
        {
            Items =
            [
                new SubscribeListItemViewModel
                {
                    Link = new Uri("https://joinrpg.ru/123/roles/5"),
                    Name = "Гриффиндор",
                    Options = new SubscribeOptionsViewModel(),
                    UserSubscriptionId = 7,
                    ProjectId = 123,
                },
            ],
            PaymentTypeNames = paymentTypeNames ?? [],
            AllowChanges = allowChanges,
            ProjectId = ProjectId,
            MasterId = MasterId,
        };
        return Render<MasterSubscribeList>(parameters => parameters
            .Add(p => p.ProjectId, ProjectId)
            .Add(p => p.MasterId, MasterId)
            .Add(p => p.InitialModel, model));
    }

    private class FakeGameSubscribeClient : IGameSubscribeClient
    {
        public Exception? FailWith { get; set; }

        public Task RemoveSubscription(ProjectIdentification projectId, int userSubscriptionsId)
            => FailWith is null ? Task.CompletedTask : Task.FromException(FailWith);

        public Task<SubscribeListViewModel> GetSubscribeForMaster(ProjectIdentification projectId, UserIdentification masterId) => throw new NotImplementedException();

        public Task SaveGroupSubscription(ProjectIdentification projectId, EditSubscribeViewModel model) => throw new NotImplementedException();

        public Task<ClaimSubscribeViewModel> GetSubscribeForClaim(ClaimIdentification claimId) => throw new NotImplementedException();

        public Task<ClaimSubscribeViewModel> SubscribeClaimToUser(ClaimIdentification claimId) => throw new NotImplementedException();

        public Task<ClaimSubscribeViewModel> UnsubscribeClaimToUser(ClaimIdentification claimId) => throw new NotImplementedException();
    }
}
