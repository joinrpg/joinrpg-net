using System.Text.Json;
using Bunit.TestDoubles;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.WebComponents;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.Web.Plots.Elements;
using JoinRpg.Web.Plots.Folders;
using JoinRpg.Web.ProjectCommon;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace JoinRpg.Web.Plots.Test;

/// <summary>
/// Форма создания и правки вводной: что уходит на сервер, какие ошибки видны до отправки и что происходит при отказе.
/// </summary>
public class PlotElementEditFormTest : BunitContext
{
    private static readonly ProjectIdentification ProjectId = new(1);
    private static readonly PlotFolderIdentification FolderId = new(ProjectId, 5);
    private const string FolderUri = "https://localhost/1/plots/edit?plotFolderId=5";

    private readonly RecordingClient client = new();

    public PlotElementEditFormTest()
    {
        Services.AddSingleton<IPlotClient>(client);
        Services.AddSingleton<IPlotUriLocator>(new FakePlotUriLocator());
        Services.AddSingleton<IUriLocator<PlotFolderIdentification>>(new FakePlotFolderUriLocator());
        _ = Services.AddJoinRpgWebComponents();
        Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        ComponentFactories.AddStub<PlotFolderSelector>();
        ComponentFactories.AddStub<RolesListSelector>();
        ComponentFactories.AddStub<CharacterSelector>();
        ComponentFactories.AddStub<CharacterGroupSelector>();
        JSInterop.Mode = JSRuntimeMode.Loose;
        // Форма на JoinEditForm: до загрузки WASM ввод заблокирован, проверяем интерактивный режим.
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
    }

    private static PlotElementCreateViewModel CreateModel() => new()
    {
        ProjectId = ProjectId,
        PlotFolderId = FolderId,
        HasPlotEditAccess = true,
        Content = "Текст",
    };

    private static PlotElementEditViewModel EditModel(PlotStatus status = PlotStatus.InWork) => new()
    {
        ProjectId = ProjectId,
        ElementId = new(FolderId, 7),
        Content = "Текст",
        TodoField = "дописать",
        Status = status,
        HasManageAccess = true,
        PlotFolderName = "Интриги",
    };

    private IRenderedComponent<PlotElementEditForm> RenderForm(PlotElementViewModelBase model)
        => Render<PlotElementEditForm>(p => p.Add(x => x.Model, model));

    private BunitNavigationManager Navigation => Services.GetRequiredService<BunitNavigationManager>();

    [Fact]
    public void Create_SendsInputAndGoesToFolder()
    {
        var cut = RenderForm(CreateModel());

        cut.Find("textarea[name$=Content]").Change("Новый текст");
        cut.Find("textarea[name$=TodoField]").Change("придумать финал");
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Navigation.Uri.ShouldBe(FolderUri));
        var created = client.Created.ShouldHaveSingleItem();
        created.Content.ShouldBe("Новый текст");
        created.TodoField.ShouldBe("придумать финал");
    }

    [Theory]
    [InlineData(PlotStatus.InWork, "Сохранить")]
    [InlineData(PlotStatus.Deleted, "Восстановить")]
    public void Edit_UpdatesAndGoesToFolder(PlotStatus status, string label)
    {
        var model = EditModel(status);
        var cut = RenderForm(model);
        cut.Find("button[type=submit]").TextContent.Trim().ShouldEndWith(label);

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Navigation.Uri.ShouldBe(FolderUri));
        client.Updated.ShouldBe([model]);
    }

    [Theory]
    [InlineData(PlotElementTypeView.RegularPlot, "Заполните текст вводной")]
    [InlineData(PlotElementTypeView.Handout, "Укажите, что выдать")]
    [InlineData(PlotElementTypeView.RoleGrid, "Выберите сетку ролей")]
    public void MissingContent_NotSentAndErrorShown(PlotElementTypeView type, string expected)
    {
        var model = EditModel();
        model.ElementType = type;
        model.Content = " ";
        var cut = RenderForm(model);

        cut.Find("form").Submit();

        cut.Markup.ShouldContain(expected);
        client.Updated.ShouldBeEmpty();
    }

    [Fact]
    public void RoleGrid_EmptyTextIsNotError()
    {
        var model = EditModel();
        model.ElementType = PlotElementTypeView.RoleGrid;
        model.ProjectRolesListId = new(ProjectId, 9);
        model.Content = "";
        var cut = RenderForm(model);

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => client.Updated.ShouldBe([model]));
    }

    [Fact]
    public async Task FolderNotSelected_ErrorDisappearsAfterChoice()
    {
        var model = CreateModel();
        model.PlotFolderId = null;
        var cut = RenderForm(model);

        cut.Find("form").Submit();
        cut.Markup.ShouldContain("Выберите сюжет");
        client.Created.ShouldBeEmpty();

        var selector = cut.FindComponent<Stub<PlotFolderSelector>>();
        await cut.InvokeAsync(() => selector.Instance.Parameters.Get(x => x.SelectedIdsChanged).InvokeAsync([FolderId]));

        model.PlotFolderId.ShouldBe(FolderId);
        cut.Markup.ShouldNotContain("Выберите сюжет");
    }

    [Fact]
    public async Task ChosenTargets_Sent()
    {
        CharacterIdentification character = new(ProjectId, 3);
        CharacterGroupIdentification group = new(ProjectId, 4);
        var cut = RenderForm(CreateModel());

        await cut.InvokeAsync(() => cut.FindComponent<Stub<CharacterSelector>>().Instance
            .Parameters.Get(x => x.SelectedCharacterIdsChanged).InvokeAsync([character]));
        await cut.InvokeAsync(() => cut.FindComponent<Stub<CharacterGroupSelector>>().Instance
            .Parameters.Get(x => x.SelectedGroupIdsChanged).InvokeAsync([group]));
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => client.Created.ShouldHaveSingleItem());
        client.Created[0].TargetCharacters.ShouldBe([character]);
        client.Created[0].TargetGroups.ShouldBe([group]);
    }

    [Theory]
    [InlineData("дописать", true, "очистите TODO")]
    [InlineData("", false, "привяжите её к персонажу или группе")]
    public void PublishNow_ImpossibleIsRefusedBeforeSending(string todo, bool hasTarget, string expected)
    {
        var model = CreateModel();
        model.PublishNow = true;
        model.TodoField = todo;
        model.TargetCharacters = hasTarget ? [new(ProjectId, 3)] : [];
        var cut = RenderForm(model);

        cut.Find("form").Submit();

        cut.Markup.ShouldContain(expected);
        client.Created.ShouldBeEmpty();
    }

    /// <summary>Ради этого форма и стала островом: отказ сервера не стирает введённое.</summary>
    [Fact]
    public void ServerRefusal_ShownAsIs_InputKept_CanSubmitAgain()
    {
        const string refusal = "Группы не найдены в проекте (возможно, удалены): 5";
        client.FailWith = new ServerProblemException(refusal);
        var cut = RenderForm(EditModel());
        cut.Find("textarea[name$=Content]").Change("Долго писал");

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => cut.Find(".join-alert").TextContent.Trim().ShouldBe(refusal));
        Navigation.History.ShouldBeEmpty();

        client.FailWith = null;
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => client.Updated.ShouldHaveSingleItem().Content.ShouldBe("Долго писал"));
        cut.FindAll(".join-alert").ShouldBeEmpty();
    }

    [Fact]
    public void UnexpectedError_GenericTextShown()
    {
        client.FailWith = new HttpRequestException("502 (Bad Gateway)");
        var cut = RenderForm(EditModel());

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Не удалось сохранить вводную"));
        cut.Markup.ShouldNotContain("Bad Gateway");
    }

    /// <summary>Модель едет в остров и обратно по JSON.</summary>
    [Fact]
    public void Models_SurviveJsonRoundTrip()
    {
        var create = CreateModel();
        create.ElementType = PlotElementTypeView.RoleGrid;
        create.ProjectRolesListId = new(ProjectId, 9);
        JsonSerializer.Deserialize<PlotElementCreateViewModel>(JsonSerializer.Serialize(create)).ShouldBeEquivalentTo(create);

        var edit = EditModel();
        edit.TargetGroups = [new(ProjectId, 4)];
        edit.Target = new TargetsInfo([], [new GroupTarget(new(ProjectId, 4), "Группа")]);
        var copy = JsonSerializer.Deserialize<PlotElementEditViewModel>(JsonSerializer.Serialize(edit)).ShouldNotBeNull();
        copy.ElementId.ShouldBe(edit.ElementId);
        copy.TargetGroups.ShouldBe(edit.TargetGroups);
        copy.Target.ShouldNotBeNull().GroupTargets.ShouldBe(edit.Target.GroupTargets);
    }

    private sealed class RecordingClient : IPlotClient
    {
        public Exception? FailWith { get; set; }
        public List<PlotElementCreateViewModel> Created { get; } = [];
        public List<PlotElementEditViewModel> Updated { get; } = [];

        public Task CreatePlotElement(PlotElementCreateViewModel model) => Complete(() => Created.Add(model));
        public Task UpdatePlotElement(PlotElementEditViewModel model) => Complete(() => Updated.Add(model));

        private Task Complete(Action record)
        {
            if (FailWith is not null)
            {
                return Task.FromException(FailWith);
            }
            record();
            return Task.CompletedTask;
        }

        public Task<PlotFolderFormViewModel> GetPlotFolderForEdit(PlotFolderIdentification plotFolderId) => throw new NotSupportedException();
        public Task<PlotFolderIdentification> CreatePlotFolder(PlotFolderFormViewModel model) => throw new NotSupportedException();
        public Task UpdatePlotFolder(PlotFolderFormViewModel model) => throw new NotSupportedException();
        public Task<PlotFolderDto[]> GetPlotFoldersList(ProjectIdentification projectId) => throw new NotSupportedException();
        public Task UnPublishVersion(PlotVersionIdentification version) => throw new NotSupportedException();
        public Task PublishVersion(PublishPlotElementViewModel model) => throw new NotSupportedException();
        public Task DeleteElement(PlotElementIdentification elementId) => throw new NotSupportedException();
        public Task UnDeleteElement(PlotElementIdentification elementId) => throw new NotSupportedException();
    }

    private sealed class FakePlotFolderUriLocator : IUriLocator<PlotFolderIdentification>
    {
        public Uri GetUri(PlotFolderIdentification target)
            => new($"https://localhost/{target.ProjectId.Value}/plots/edit?plotFolderId={target.PlotFolderId}");
    }

    private sealed class FakePlotUriLocator : IPlotUriLocator
    {
        public Uri GetListUri(ProjectIdentification projectId, PlotListFilterView filter) => new($"https://localhost/{projectId.Value}/plots");
        public Uri GetElementInFolderUri(PlotElementIdentification elementId) => throw new NotSupportedException();
        public Uri GetEditElementUri(PlotElementIdentification elementId) => throw new NotSupportedException();
        public Uri GetCopyElementUri(PlotElementIdentification elementId) => throw new NotSupportedException();
        public Uri GetVersionUri(PlotVersionIdentification versionId) => throw new NotSupportedException();
        public Uri GetPrintVersionUri(PlotVersionIdentification versionId) => throw new NotSupportedException();
    }
}
