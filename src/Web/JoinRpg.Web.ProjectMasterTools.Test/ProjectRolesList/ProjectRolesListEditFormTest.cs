using Bunit;
using JoinRpg.Common.WebComponents;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Web.ProjectCommon;
using JoinRpg.Web.ProjectCommon.Fields;
using JoinRpg.Web.ProjectMasterTools.ProjectRolesLists;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Xunit;

namespace JoinRpg.Web.ProjectMasterTools.Test.ProjectRolesList;

public class ProjectRolesListEditFormTest : BunitContext
{
    private readonly ProjectIdentification projectId = new(123);
    private readonly FailingProjectRolesListClient client = new();
    private readonly FakeFieldsClient fieldsClient = new();

    public ProjectRolesListEditFormTest()
    {
        Services.AddSingleton<IProjectRolesListClient>(client);
        Services.AddSingleton<ICharacterGroupsClient>(new EmptyCharacterGroupsClient());
        Services.AddSingleton<IProjectFieldsClient>(fieldsClient);
        _ = Services.AddJoinRpgWebComponents();
        _ = AddBunitPersistentComponentState();
        Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        JSInterop.Mode = JSRuntimeMode.Loose;
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
    }

    [Fact]
    public void ShouldShowServerRefusal()
    {
        client.FailWith = new ServerProblemException("Проект заблокирован, изменения запрещены");
        var cut = RenderForm();

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Проект заблокирован, изменения запрещены"));
    }

    [Fact]
    public void ShouldNotShowMessageOfUnexpectedException()
    {
        client.FailWith = new HttpRequestException("Response status code does not indicate success: 502 (Bad Gateway).");
        var cut = RenderForm();

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Не удалось сохранить сетку ролей"));
        cut.Markup.ShouldNotContain("Bad Gateway");
    }

    [Fact]
    public void ShouldWarnAboutNonPublicFieldsInPublicGrid()
    {
        // #6407: непубличное поле в публичной сетке не запрещаем, но предупреждаем, что его значения увидят все.
        fieldsClient.Fields.Add(new ProjectFieldDto(new(projectId, 1), "Публичное", ProjectFieldType.String, FieldBoundTo.Character));
        fieldsClient.Fields.Add(new ProjectFieldDto(new(projectId, 2), "Мастерское", ProjectFieldType.String, FieldBoundTo.Character,
            Visibility: ProjectFieldVisibility.MasterOnly));

        var cut = RenderForm([new(projectId, 1), new(projectId, 2)]);

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Поля «Мастерское» не публичные"));
        cut.Markup.ShouldNotContain("«Публичное»");
    }

    [Fact]
    public void ShouldNotWarnAboutPublicFields()
    {
        fieldsClient.Fields.Add(new ProjectFieldDto(new(projectId, 1), "Публичное", ProjectFieldType.String, FieldBoundTo.Character));

        var cut = RenderForm([new(projectId, 1)]);

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Публичное"));
        cut.Markup.ShouldNotContain("не публичные");
    }

    [Fact]
    public void ShouldToggleWarningWithPublicMode()
    {
        fieldsClient.Fields.Add(new ProjectFieldDto(new(projectId, 2), "Мастерское", ProjectFieldType.String, FieldBoundTo.Character,
            Visibility: ProjectFieldVisibility.MasterOnly));
        var cut = RenderForm([new(projectId, 2)]);
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Поля «Мастерское» не публичные"));

        cut.Find("input[type=checkbox]").Change(false);
        cut.Markup.ShouldNotContain("не публичные");

        cut.Find("input[type=checkbox]").Change(true);
        cut.Markup.ShouldContain("Поля «Мастерское» не публичные");
    }

    [Fact]
    public void ShouldNotWarnAboutNonPublicFieldsInNonPublicGrid()
    {
        fieldsClient.Fields.Add(new ProjectFieldDto(new(projectId, 2), "Мастерское", ProjectFieldType.String, FieldBoundTo.Character,
            Visibility: ProjectFieldVisibility.MasterOnly));

        var cut = RenderForm([new(projectId, 2)], publicMode: false);

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Мастерское"));
        cut.Markup.ShouldNotContain("не публичные");
    }

    [Fact]
    public void ShouldKeepDeletedFieldsAndWarnAboutTheirVisibility()
    {
        // #6407: удалённое поле остаётся в сетке, пока его не уберут вручную, — и продолжает показывать значения.
        fieldsClient.Fields.Add(new ProjectFieldDto(new(projectId, 1), "Живое", ProjectFieldType.String, FieldBoundTo.Character));
        fieldsClient.Fields.Add(new ProjectFieldDto(new(projectId, 2), "Удалённое мастерское", ProjectFieldType.String, FieldBoundTo.Character,
            IsActive: false, Visibility: ProjectFieldVisibility.MasterOnly));
        var model = new EditProjectRolesListViewModel { Name = "Все роли", PublicMode = true, Fields = [new(projectId, 1), new(projectId, 2)] };

        var cut = Render<ProjectRolesListEditForm>(parameters => parameters
            .Add(p => p.ProjectId, projectId)
            .Add(p => p.Model, model));

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Поля «Удалённое мастерское» не публичные"));
        model.Fields.ShouldBe([new ProjectFieldIdentification(projectId, 1), new ProjectFieldIdentification(projectId, 2)]);
    }

    private IRenderedComponent<ProjectRolesListEditForm> RenderForm(IReadOnlyList<ProjectFieldIdentification>? fields = null, bool publicMode = true)
        => Render<ProjectRolesListEditForm>(parameters => parameters
            .Add(p => p.ProjectId, projectId)
            .Add(p => p.Model, new EditProjectRolesListViewModel { Name = "Все роли", PublicMode = publicMode, Fields = fields ?? [] }));

    private class FailingProjectRolesListClient : IProjectRolesListClient
    {
        public Exception FailWith { get; set; } = new InvalidOperationException();

        public Task<ProjectRolesListViewModel> Create(ProjectIdentification projectId, AddProjectRolesListViewModel model)
            => Task.FromException<ProjectRolesListViewModel>(FailWith);

        public Task<ProjectRolesListViewModel> Update(DomainTypes.ProjectMetadata.ProjectRolesList model)
            => Task.FromException<ProjectRolesListViewModel>(FailWith);

        public Task<ProjectRolesListViewModel> GetList(ProjectIdentification projectId) => throw new NotImplementedException();

        public Task<DomainTypes.ProjectMetadata.ProjectRolesList> GetById(ProjectRolesListIdentification id)
            => throw new NotImplementedException();

        public Task Remove(ProjectRolesListIdentification projectRolesListId) => throw new NotImplementedException();

        public Task<ProjectRolesListViewModel> SetDefault(ProjectRolesListIdentification id) => throw new NotImplementedException();
    }

    private class EmptyCharacterGroupsClient : ICharacterGroupsClient
    {
        public Task<List<CharacterGroupDto>> GetRealCharacterGroups(int projectId) => Task.FromResult(new List<CharacterGroupDto>());

        public Task<List<CharacterGroupDto>> GetCharacterGroupsWithSpecial(int projectId) => Task.FromResult(new List<CharacterGroupDto>());

        public Task<List<CharacterGroupDto>> GetValidParentGroups(CharacterGroupIdentification groupId)
            => Task.FromResult(new List<CharacterGroupDto>());
    }

    private class FakeFieldsClient : IProjectFieldsClient
    {
        public List<ProjectFieldDto> Fields { get; } = [];

        public Task<List<ProjectFieldDto>> GetProjectFields(ProjectIdentification projectId) => Task.FromResult(Fields.ToList());
    }
}
