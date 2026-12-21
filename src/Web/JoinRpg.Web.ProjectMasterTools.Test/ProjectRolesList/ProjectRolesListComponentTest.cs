using Bunit;
using JoinRpg.Common.WebComponents;
using JoinRpg.DomainTypes;
using JoinRpg.Web.ProjectMasterTools.ProjectRolesLists;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Xunit;

namespace JoinRpg.Web.ProjectMasterTools.Test.ProjectRolesList;

public class ProjectRolesListComponentTest : BunitContext
{
    private readonly FakeProjectRolesListClient _client = new();
    private readonly ProjectIdentification _projectId = new(123);

    public ProjectRolesListComponentTest()
    {
        Services.AddSingleton<IProjectRolesListClient>(_client);
        Services.AddSingleton<ILogger<ProjectRolesListGrid>>(new NullLogger<ProjectRolesListGrid>());
        // После регистрации сервисов: SetRendererInfo уже читает контейнер.
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
    }

    [Fact(Skip = "Need to fix loading message test")]
    public void ShouldRenderLoadingMessageWhenModelNull()
    {
        // Arrange
        _client.NextGetListResult = null; // will cause OnInitializedAsync to set _model null

        // Act
        var cut = Render<ProjectRolesListGrid>(
            parameters => parameters.Add(p => p.ProjectId, _projectId));

        // Assert
        cut.Find("div.join-alert").ShouldNotBeNull();
    }

    [Fact]
    public void ShouldRenderEmptyListWhenNoItems()
    {
        // Arrange
        _client.NextGetListResult = new ProjectRolesListViewModel([], HasEditAccess: true);

        // Act
        var cut = Render<ProjectRolesListGrid>(
            parameters => parameters.Add(p => p.ProjectId, _projectId));

        // Assert
        cut.FindAll("li.join-item-list-panel__item").ShouldBeEmpty();
        cut.Find("li.join-item-list-panel__empty").TextContent.ShouldContain("Сеток ролей пока нет");
    }

    [Fact]
    public void ShouldRenderAddLinkWhenHasEditAccess()
    {
        // Arrange
        _client.NextGetListResult = new ProjectRolesListViewModel([], HasEditAccess: true);

        // Act
        var cut = Render<ProjectRolesListGrid>(
            parameters => parameters.Add(p => p.ProjectId, _projectId));

        // Assert
        var addLink = cut.Find("a.join-button");
        addLink.GetAttribute("href").ShouldBe("/123/tools/roleslist/edit");
        addLink.TextContent.ShouldContain("Добавить сетку");
    }

    [Fact]
    public void ShouldShowReadOnlyNoticeInsteadOfActionsWhenNoEditAccess()
    {
        // Arrange
        var model = OneListModel(hasEditAccess: false);

        // Act
        var cut = Render<ProjectRolesListGrid>(parameters => parameters
            .Add(p => p.ProjectId, _projectId)
            .Add(p => p.InitialModel, model));

        // Assert
        cut.Find(".join-item-list-panel__read-only").TextContent.ShouldContain("Только просмотр");
        cut.FindAll("li.join-item-list-panel__item").Count.ShouldBe(1);
        cut.FindAll(".join-button").ShouldBeEmpty();
    }

    [Fact]
    public void ShouldShowServerRefusalAndRestoreRowWhenRemoveRefused()
    {
        _client.FailWith = new ServerProblemException("Проект заблокирован, изменения запрещены");
        var cut = RenderWithOneList();

        ClickButton(cut, "Удалить сетку «Все роли»");

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Проект заблокирован, изменения запрещены"));
        cut.FindAll("li.join-item-list-panel__item").Count.ShouldBe(1);
    }

    [Fact]
    public void ShouldShowGenericTextAndRestoreRowWhenRemoveFailsUnexpectedly()
    {
        _client.FailWith = new HttpRequestException("Response status code does not indicate success: 502 (Bad Gateway).");
        var cut = RenderWithOneList();

        ClickButton(cut, "Удалить сетку «Все роли»");

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Не удалось удалить сетку ролей"));
        cut.Markup.ShouldNotContain("Bad Gateway");
        cut.FindAll("li.join-item-list-panel__item").Count.ShouldBe(1);
    }

    [Fact]
    public void ShouldShowServerRefusalWhenSetDefaultRefused()
    {
        _client.FailWith = new ServerProblemException("Недостаточно прав для этого действия");
        var cut = RenderWithOneList();

        ClickButton(cut, "Сделать по умолчанию");

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Недостаточно прав для этого действия"));
    }

    [Fact]
    public void ShouldShowGenericTextWhenSetDefaultFailsUnexpectedly()
    {
        _client.FailWith = new InvalidOperationException("Sequence contains no elements");
        var cut = RenderWithOneList();

        ClickButton(cut, "Сделать по умолчанию");

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Не удалось сделать сетку ролей сеткой по умолчанию"));
        cut.Markup.ShouldNotContain("Sequence contains no elements");
    }

    [Fact]
    public void DefaultListCanBeEditedButNotRemovedOrMadeDefaultAgain()
    {
        var cut = Render<ProjectRolesListGrid>(parameters => parameters
            .Add(p => p.ProjectId, _projectId)
            .Add(p => p.InitialModel, OneListModel(hasEditAccess: true, isDefault: true)));

        cut.Find("a[aria-label='Редактировать сетку «Все роли»']").ShouldNotBeNull();
        cut.FindAll("li.join-item-list-panel__item button").ShouldBeEmpty();
    }

    private IRenderedComponent<ProjectRolesListGrid> RenderWithOneList()
        => Render<ProjectRolesListGrid>(parameters => parameters
            .Add(p => p.ProjectId, _projectId)
            .Add(p => p.InitialModel, OneListModel(hasEditAccess: true)));

    private ProjectRolesListViewModel OneListModel(bool hasEditAccess, bool isDefault = false)
    {
        var rolesList = new DomainTypes.ProjectMetadata.ProjectRolesList(
            _projectId, "Все роли", fields: [], DomainTypes.ProjectMetadata.RolesGridGroupsViewMode.None)
        {
            ProjectRolesListId = new(_projectId, 7),
        };
        return new ProjectRolesListViewModel(
            [new ProjectRolesListItemViewModel(rolesList, CharacterGroup: null, isDefault)],
            hasEditAccess);
    }

    // Кнопка с текстом ищется по тексту, кнопка-иконка — по aria-label.
    private static void ClickButton(IRenderedComponent<ProjectRolesListGrid> cut, string label)
        => cut.FindAll("button")
            .First(b => b.TextContent.Contains(label) || b.GetAttribute("aria-label") == label)
            .Click();

    private class FakeProjectRolesListClient : IProjectRolesListClient
    {
        public Exception? FailWith { get; set; }
        public ProjectRolesListViewModel? NextGetListResult { get; set; }
        public ProjectRolesListViewModel? NextCreateResult { get; set; }
        public ProjectRolesListViewModel? NextUpdateResult { get; set; }

        public Task<ProjectRolesListViewModel> GetList(ProjectIdentification projectId)
        {
            return Task.FromResult(NextGetListResult ?? new ProjectRolesListViewModel([], HasEditAccess: true));
        }

        public Task<ProjectRolesListViewModel> Create(ProjectIdentification projectId, AddProjectRolesListViewModel model)
        {
            return Task.FromResult(NextCreateResult ?? new ProjectRolesListViewModel([], HasEditAccess: true));
        }

        public Task<ProjectRolesListViewModel> Update(DomainTypes.ProjectMetadata.ProjectRolesList model)
        {
            return Task.FromResult(NextUpdateResult ?? new ProjectRolesListViewModel([], HasEditAccess: true));
        }

        public Task<DomainTypes.ProjectMetadata.ProjectRolesList> GetById(JoinRpg.DomainTypes.ProjectMetadata.ProjectRolesListIdentification id)
        {
            throw new NotImplementedException();
        }

        public Task Remove(JoinRpg.DomainTypes.ProjectMetadata.ProjectRolesListIdentification projectRolesListId)
        {
            return FailWith is null ? Task.CompletedTask : Task.FromException(FailWith);
        }

        public Task<ProjectRolesListViewModel> SetDefault(JoinRpg.DomainTypes.ProjectMetadata.ProjectRolesListIdentification id)
        {
            return FailWith is null
                ? Task.FromResult(NextGetListResult ?? new ProjectRolesListViewModel([], HasEditAccess: true))
                : Task.FromException<ProjectRolesListViewModel>(FailWith);
        }
    }
}
