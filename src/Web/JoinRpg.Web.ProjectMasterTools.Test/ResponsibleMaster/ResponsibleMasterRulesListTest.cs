using Bunit;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.WebComponents;
using JoinRpg.DomainTypes;
using JoinRpg.Web.ProjectCommon;
using JoinRpg.Web.ProjectMasterTools.ResponsibleMaster;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Xunit;

namespace JoinRpg.Web.ProjectMasterTools.Test.ResponsibleMaster;

public class ResponsibleMasterRulesListTest : BunitContext
{
    private readonly FakeResponsibleMasterRuleClient client = new();

    public ResponsibleMasterRulesListTest()
    {
        Services.AddSingleton<IResponsibleMasterRuleClient>(client);
        Services.AddSingleton<IUriLocator<UserLinkViewModel>>(new FakeUriLocator());
        Services.AddSingleton<IUriLocator<CharacterGroupIdentification>>(new FakeUriLocator());
        Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        // После регистрации сервисов: SetRendererInfo уже читает контейнер.
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
    }

    [Fact]
    public void ShouldShowServerRefusalAndRestoreRowWhenRemoveRefused()
    {
        client.FailWith = new ServerProblemException("Проект в архиве, изменения запрещены");
        var cut = RenderWithOneRule();

        cut.Find("button[aria-label='Удалить правило для группы Гриффиндор']").Click();

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Проект в архиве, изменения запрещены"));
        cut.FindAll("li.join-item-list-panel__item").Count.ShouldBe(1);
    }

    [Fact]
    public void ShouldShowGenericTextAndRestoreRowWhenRemoveFailsUnexpectedly()
    {
        client.FailWith = new HttpRequestException("Response status code does not indicate success: 502 (Bad Gateway).");
        var cut = RenderWithOneRule();

        cut.Find("button[aria-label='Удалить правило для группы Гриффиндор']").Click();

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Не удалось удалить правило"));
        cut.Markup.ShouldNotContain("Bad Gateway");
        cut.FindAll("li.join-item-list-panel__item").Count.ShouldBe(1);
    }

    private IRenderedComponent<ResponsibleMasterRulesList> RenderWithOneRule()
    {
        var model = new ResponsibleMasterRuleListViewModel(
            [new ResponsibleMasterRuleViewModel(
                Id: 5,
                new CharacterGroupLinkSlimViewModel(new CharacterGroupIdentification(new ProjectIdentification(123), 5), "Гриффиндор", IsPublic: true, IsActive: true),
                UserLinkViewModel.Hidden)],
            HasEditAccess: true);
        return Render<ResponsibleMasterRulesList>(parameters => parameters
            .Add(p => p.ProjectId, 123)
            .Add(p => p.InitialModel, model));
    }

    private class FakeResponsibleMasterRuleClient : IResponsibleMasterRuleClient
    {
        public Exception? FailWith { get; set; }

        public Task RemoveResponsibleMasterRule(ProjectIdentification projectId, int ruleId)
            => FailWith is null ? Task.CompletedTask : Task.FromException(FailWith);

        public Task<ResponsibleMasterRuleListViewModel> AddResponsibleMasterRule(ProjectIdentification projectId, int groupId, int masterId)
            => throw new NotImplementedException();

        public Task<ResponsibleMasterRuleListViewModel> GetResponsibleMasterRuleList(ProjectIdentification projectId)
            => throw new NotImplementedException();
    }

    private sealed class FakeUriLocator : IUriLocator<UserLinkViewModel>, IUriLocator<CharacterGroupIdentification>
    {
        public Uri GetUri(UserLinkViewModel target) => new("https://joinrpg.ru/user/" + target.UserId?.Value);

        public Uri GetUri(CharacterGroupIdentification target) => new("https://joinrpg.ru/group/" + target.CharacterGroupId);
    }
}
