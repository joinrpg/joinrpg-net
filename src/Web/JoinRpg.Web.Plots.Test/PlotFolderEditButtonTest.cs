using JoinRpg.Common.WebComponents;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.Web.Plots.Elements;
using JoinRpg.Web.Plots.Folders;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace JoinRpg.Web.Plots.Test;

/// <summary>
/// Диалог правки сюжета: форма загружается при открытии, повторное открытие не теряет ввод и не показывает старое.
/// </summary>
public class PlotFolderEditButtonTest : BunitContext
{
    private static readonly PlotFolderIdentification FolderId = new(new ProjectIdentification(1), 5);

    private readonly FakeClient client = new();
    private readonly BunitJSModuleInterop module;

    public PlotFolderEditButtonTest()
    {
        Services.AddSingleton<IPlotClient>(client);
        Services.AddSingleton<IPlotUriLocator>(new FakePlotUriLocator());
        _ = Services.AddJoinRpgWebComponents();
        Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        JSInterop.Mode = JSRuntimeMode.Loose;
        module = JSInterop.SetupModule("./_content/JoinRpg.Common.WebComponents/component-interop.js");
        module.Mode = JSRuntimeMode.Loose;
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
    }

    private IRenderedComponent<PlotFolderEditButton> RenderButton()
        => Render<PlotFolderEditButton>(p => p.Add(x => x.PlotFolderId, FolderId));

    private static void Open(IRenderedComponent<PlotFolderEditButton> cut)
        => cut.FindAll("button").First(b => b.Closest("dialog") is null).Click();

    private static string? Title(IRenderedComponent<PlotFolderEditButton> cut)
        => cut.Find("dialog form input").GetAttribute("value");

    [Fact]
    public void FormIsLoadedOnlyOnOpen()
    {
        var cut = RenderButton();
        client.Requests.ShouldBeEmpty();
        cut.FindAll("form").ShouldBeEmpty();

        Open(cut);
        _ = module.VerifyInvoke("showModal");
        client.Requests.ShouldHaveSingleItem().SetResult(Form("Интриги"));

        cut.WaitForAssertion(() => Title(cut).ShouldBe("Интриги"));
    }

    [Fact]
    public async Task Cancel_ClosesDialog_NextOpenLoadsAgain()
    {
        var cut = RenderButton();
        Open(cut);
        client.Requests[0].SetResult(Form("Интриги"));
        cut.WaitForAssertion(() => Title(cut).ShouldBe("Интриги"));

        // Рендерер ещё может быть занят загруженной формой: синхронный Click() вернулся бы раньше обработчика (#6946)
        await cut.FindAll("dialog form button").Single(b => b.TextContent.Trim() == "Отменить").ClickAsync(new MouseEventArgs());
        _ = module.VerifyInvoke("closeModal");
        await cut.Find("dialog").TriggerEventAsync("onclose", EventArgs.Empty);

        Open(cut);
        cut.WaitForAssertion(() => client.Requests.Count.ShouldBe(2));
        client.Requests[1].SetResult(Form("Новые интриги"));
        cut.WaitForAssertion(() => Title(cut).ShouldBe("Новые интриги"));
    }

    /// <summary>Второй ответ затёр бы то, что мастер успел ввести после первого.</summary>
    [Fact]
    public async Task ReopenWhileLoading_DoesNotRequestTwice()
    {
        var cut = RenderButton();
        Open(cut);
        await cut.Find("dialog").TriggerEventAsync("onclose", EventArgs.Empty);
        Open(cut);

        client.Requests.ShouldHaveSingleItem().SetResult(Form("Интриги"));

        cut.WaitForAssertion(() => Title(cut).ShouldBe("Интриги"));
    }

    /// <summary>Сохранение удалённого сюжета его восстанавливает — мастер должен узнать об этом до открытия формы.</summary>
    [Theory]
    [InlineData(false, "Изменить", "Редактирование сюжета")]
    [InlineData(true, "Восстановить", "Восстановление сюжета")]
    public void DeletedFolder_OffersRestore(bool isDeleted, string label, string caption)
    {
        var cut = Render<PlotFolderEditButton>(p => p.Add(x => x.PlotFolderId, FolderId).Add(x => x.IsDeleted, isDeleted));

        cut.FindAll("button").First(b => b.Closest("dialog") is null).TextContent.Trim().ShouldBe(label);
        cut.Find("dialog").TextContent.ShouldContain(caption);
    }

    [Fact]
    public void ServerRefusal_ShownAsIs()
    {
        const string refusal = "Запрошенный объект не найден — возможно, он был удалён";
        var cut = RenderButton();
        Open(cut);

        client.Requests[0].SetException(new ServerProblemException(refusal));

        cut.WaitForAssertion(() => cut.Find("dialog").TextContent.ShouldContain(refusal));
        cut.FindAll("form").ShouldBeEmpty();
    }

    [Fact]
    public void UnexpectedError_GenericTextShown()
    {
        var cut = RenderButton();
        Open(cut);

        client.Requests[0].SetException(new HttpRequestException("502 (Bad Gateway)"));

        cut.WaitForAssertion(() => cut.Find("dialog").TextContent.ShouldContain("Не удалось загрузить сюжет"));
        cut.Markup.ShouldNotContain("Bad Gateway");
    }

    private static PlotFolderFormViewModel Form(string title) => new()
    {
        ProjectId = FolderId.ProjectId,
        PlotFolderId = FolderId,
        PlotFolderTitleAndTags = title,
    };

    private sealed class FakeClient : IPlotClient
    {
        public List<TaskCompletionSource<PlotFolderFormViewModel>> Requests { get; } = [];

        public Task<PlotFolderFormViewModel> GetPlotFolderForEdit(PlotFolderIdentification plotFolderId)
        {
            plotFolderId.ShouldBe(FolderId);
            Requests.Add(new());
            return Requests[^1].Task;
        }

        public Task<PlotFolderIdentification> CreatePlotFolder(PlotFolderFormViewModel model) => throw new NotSupportedException();
        public Task UpdatePlotFolder(PlotFolderFormViewModel model) => throw new NotSupportedException();
        public Task<PlotFolderDto[]> GetPlotFoldersList(ProjectIdentification projectId) => throw new NotSupportedException();
        public Task CreatePlotElement(PlotElementCreateViewModel model) => throw new NotSupportedException();
        public Task UpdatePlotElement(PlotElementEditViewModel model) => throw new NotSupportedException();
        public Task UnPublishVersion(PlotVersionIdentification version) => throw new NotSupportedException();
        public Task PublishVersion(PublishPlotElementViewModel model) => throw new NotSupportedException();
        public Task DeleteElement(PlotElementIdentification elementId) => throw new NotSupportedException();
        public Task UnDeleteElement(PlotElementIdentification elementId) => throw new NotSupportedException();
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
