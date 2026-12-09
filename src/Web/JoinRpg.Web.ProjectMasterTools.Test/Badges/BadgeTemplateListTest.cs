using Bunit;
using JoinRpg.Common.WebComponents;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.ProjectMetadata.Badges;
using JoinRpg.Web.ProjectMasterTools.Badges;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Xunit;

namespace JoinRpg.Web.ProjectMasterTools.Test.Badges;

public class BadgeTemplateListTest : BunitContext
{
    private static readonly ProjectIdentification ProjectId = new(123);

    private readonly FakeBadgeTemplateClient client = new();

    public BadgeTemplateListTest()
    {
        Services.AddSingleton<IBadgeTemplateClient>(client);
        Services.AddSingleton<IBadgeTemplateUriLocator>(new FakeUriLocator());
        Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        // После регистрации сервисов: SetRendererInfo уже читает контейнер.
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
    }

    [Fact]
    public void ShouldExplainReadOnlyAndHideActionsWithoutEditAccess()
    {
        client.List = new BadgeTemplateListViewModel([Template(1, "Игрок", isActive: true)], HasEditAccess: false);

        var cut = Render<BadgeTemplateList>(p => p.Add(x => x.ProjectId, ProjectId));

        cut.Find(".join-item-list-panel__read-only").TextContent.ShouldContain("Только просмотр");
        cut.FindAll("button").ShouldBeEmpty();
        cut.Markup.ShouldNotContain("Добавить шаблон");
        cut.FindAll(".join-item-list-panel__content a").ShouldBeEmpty();
    }

    [Fact]
    public void ShouldLinkNameToEditAndShowSizeWithEditAccess()
    {
        client.List = new BadgeTemplateListViewModel([Template(1, "Игрок", isActive: true)], HasEditAccess: true);

        var cut = Render<BadgeTemplateList>(p => p.Add(x => x.ProjectId, ProjectId));

        var link = cut.Find(".join-item-list-panel__content a");
        link.TextContent.ShouldBe("Игрок");
        link.GetAttribute("href").ShouldBe("https://joinrpg.ru/badges/1");
        cut.Find(".join-item-list-panel__content").TextContent.ShouldContain("90 × 55 мм");
    }

    // Пустая панель сказала бы «Шаблонов бейджей пока нет.» — при ошибке загрузки это неправда.
    [Fact]
    public void ShouldShowOnlyErrorWhenLoadFails()
    {
        client.GetListFailWith = new HttpRequestException("Response status code does not indicate success: 502 (Bad Gateway).");

        var cut = Render<BadgeTemplateList>(p => p.Add(x => x.ProjectId, ProjectId));

        cut.Markup.ShouldContain("Не удалось загрузить шаблоны бейджей");
        cut.FindAll(".join-item-list-panel").ShouldBeEmpty();
        cut.Markup.ShouldNotContain("Шаблонов бейджей пока нет.");
    }

    [Fact]
    public void ShouldReloadListAfterRemove()
    {
        client.List = new BadgeTemplateListViewModel([Template(1, "Игрок", isActive: true)], HasEditAccess: true);
        var cut = Render<BadgeTemplateList>(p => p.Add(x => x.ProjectId, ProjectId));
        client.List = new BadgeTemplateListViewModel([Template(1, "Игрок", isActive: false)], HasEditAccess: true);

        cut.Find("button[aria-label='Удалить шаблон «Игрок»']").Click();

        cut.WaitForAssertion(() => cut.Find(".join-item-list-panel__actions button").TextContent.ShouldContain("Восстановить"));
        client.Removed.ShouldBe([new ProjectBadgeTemplateIdentification(ProjectId, 1)]);
    }

    [Fact]
    public void ShouldShowEmptyContentWhenNoTemplates()
    {
        client.List = new BadgeTemplateListViewModel([], HasEditAccess: true);

        var cut = Render<BadgeTemplateList>(p => p.Add(x => x.ProjectId, ProjectId));

        cut.Find(".join-item-list-panel__empty").TextContent.ShouldBe("Шаблонов бейджей пока нет.");
    }

    [Fact]
    public void ShouldShowRestoreForRemovedTemplate()
    {
        client.List = new BadgeTemplateListViewModel([Template(1, "Игрок", isActive: false)], HasEditAccess: true);

        var cut = Render<BadgeTemplateList>(p => p.Add(x => x.ProjectId, ProjectId));

        cut.Find("li.join-item-list-panel__item").TextContent.ShouldContain("удалён");
        cut.Find(".join-item-list-panel__actions button").TextContent.ShouldContain("Восстановить");
    }

    [Fact]
    public void ShouldShowServerRefusalWhenRemoveRefused()
    {
        client.List = new BadgeTemplateListViewModel([Template(1, "Игрок", isActive: true)], HasEditAccess: true);
        client.FailWith = new ServerProblemException("Проект заблокирован, изменения запрещены");
        var cut = Render<BadgeTemplateList>(p => p.Add(x => x.ProjectId, ProjectId));

        cut.Find("button[aria-label='Удалить шаблон «Игрок»']").Click();

        cut.WaitForAssertion(() => cut.Find(".join-item-list-panel__description").TextContent.ShouldContain("Проект заблокирован, изменения запрещены"));
        cut.FindAll("li.join-item-list-panel__item").Count.ShouldBe(1);
    }

    [Fact]
    public void ShouldShowGenericTextWhenRemoveFailsUnexpectedly()
    {
        client.List = new BadgeTemplateListViewModel([Template(1, "Игрок", isActive: true)], HasEditAccess: true);
        client.FailWith = new HttpRequestException("Response status code does not indicate success: 502 (Bad Gateway).");
        var cut = Render<BadgeTemplateList>(p => p.Add(x => x.ProjectId, ProjectId));

        cut.Find("button[aria-label='Удалить шаблон «Игрок»']").Click();

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Не удалось изменить шаблон бейджа"));
        cut.Markup.ShouldNotContain("Bad Gateway");
    }

    private static BadgeTemplateListItemViewModel Template(int id, string name, bool isActive)
        => new(new ProjectBadgeTemplateIdentification(ProjectId, id), name, WidthMm: 90, HeightMm: 55, isActive);

    private class FakeBadgeTemplateClient : IBadgeTemplateClient
    {
        public BadgeTemplateListViewModel List { get; set; } = new([], HasEditAccess: true);

        public Exception? FailWith { get; set; }

        public Exception? GetListFailWith { get; set; }

        public List<ProjectBadgeTemplateIdentification> Removed { get; } = [];

        public Task<BadgeTemplateListViewModel> GetList(ProjectIdentification projectId)
            => GetListFailWith is null ? Task.FromResult(List) : Task.FromException<BadgeTemplateListViewModel>(GetListFailWith);

        public Task Remove(ProjectBadgeTemplateIdentification id)
        {
            if (FailWith is not null)
            {
                return Task.FromException(FailWith);
            }
            Removed.Add(id);
            return Task.CompletedTask;
        }

        public Task Restore(ProjectBadgeTemplateIdentification id) => FailWith is null ? Task.CompletedTask : Task.FromException(FailWith);

        public Task<EditBadgeTemplateViewModel> GetById(ProjectBadgeTemplateIdentification id) => throw new NotImplementedException();

        public Task<ProjectBadgeTemplateIdentification> Create(ProjectIdentification projectId, EditBadgeTemplateViewModel model) => throw new NotImplementedException();

        public Task Update(ProjectBadgeTemplateIdentification id, EditBadgeTemplateViewModel model) => throw new NotImplementedException();
    }

    private sealed class FakeUriLocator : IBadgeTemplateUriLocator
    {
        public Uri GetListUri(ProjectIdentification projectId) => new($"https://joinrpg.ru/{projectId.Value}/tools/badges");

        public Uri GetCreateUri(ProjectIdentification projectId) => new($"https://joinrpg.ru/{projectId.Value}/tools/badges/create");

        public Uri GetEditUri(ProjectBadgeTemplateIdentification id) => new($"https://joinrpg.ru/badges/{id.ProjectBadgeTemplateId}");
    }
}
