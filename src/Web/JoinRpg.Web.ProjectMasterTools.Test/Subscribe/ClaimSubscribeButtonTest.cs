using Bunit;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.WebComponents;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Users;
using JoinRpg.Web.ProjectMasterTools.Subscribe;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Xunit;

namespace JoinRpg.Web.ProjectMasterTools.Test.Subscribe;

public class ClaimSubscribeButtonTest : BunitContext
{
    private static readonly ClaimIdentification ClaimId = new(new ProjectIdentification(123), 5);

    private readonly FakeGameSubscribeClient client = new();

    public ClaimSubscribeButtonTest()
    {
        Services.AddSingleton<IGameSubscribeClient>(client);
        Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
    }

    [Fact]
    public void ShouldShowServerRefusal()
    {
        client.FailWith = new ServerProblemException("Проект заблокирован, изменения запрещены");
        var cut = Render<ClaimSubscribeButton>(parameters => parameters.Add(p => p.ClaimId, ClaimId));

        cut.FindAll("button").First(b => b.TextContent.Contains("Подписаться")).Click();

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Проект заблокирован, изменения запрещены"));
    }

    [Fact]
    public void ShouldShowGenericTextWhenFailsUnexpectedly()
    {
        client.FailWith = new HttpRequestException("Response status code does not indicate success: 502 (Bad Gateway).");
        var cut = Render<ClaimSubscribeButton>(parameters => parameters.Add(p => p.ClaimId, ClaimId));

        cut.FindAll("button").First(b => b.TextContent.Contains("Подписаться")).Click();

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Не удалось подписаться на заявку"));
        cut.Markup.ShouldNotContain("Bad Gateway");
    }

    [Fact]
    public void ShouldShowLoadRefusalInsteadOfEndlessLoading()
    {
        client.LoadFailWith = new ServerProblemException("Недостаточно прав для этого действия");
        var cut = Render<ClaimSubscribeButton>(parameters => parameters.Add(p => p.ClaimId, ClaimId));

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Не удалось загрузить: Недостаточно прав для этого действия"));
        cut.FindAll("button").ShouldBeEmpty();
    }

    private class FakeGameSubscribeClient : IGameSubscribeClient
    {
        public Exception? FailWith { get; set; }

        public Exception? LoadFailWith { get; set; }

        public Task<ClaimSubscribeViewModel> GetSubscribeForClaim(ClaimIdentification claimId)
            => LoadFailWith is null
                ? Task.FromResult(new ClaimSubscribeViewModel { IsDirect = false, ParentSubscribe = SubscriptionOptions.CreateNoneSet() })
                : Task.FromException<ClaimSubscribeViewModel>(LoadFailWith);

        public Task<ClaimSubscribeViewModel> SubscribeClaimToUser(ClaimIdentification claimId)
            => FailWith is null
                ? Task.FromResult(new ClaimSubscribeViewModel { IsDirect = true, ParentSubscribe = SubscriptionOptions.CreateNoneSet() })
                : Task.FromException<ClaimSubscribeViewModel>(FailWith);

        public Task<ClaimSubscribeViewModel> UnsubscribeClaimToUser(ClaimIdentification claimId) => throw new NotImplementedException();

        public Task<SubscribeListViewModel> GetSubscribeForMaster(ProjectIdentification projectId, UserIdentification masterId) => throw new NotImplementedException();

        public Task RemoveSubscription(ProjectIdentification projectId, int userSubscriptionsId) => throw new NotImplementedException();

        public Task SaveGroupSubscription(ProjectIdentification projectId, EditSubscribeViewModel model) => throw new NotImplementedException();
    }
}
