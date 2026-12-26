using System.Text.Json;
using Bunit.TestDoubles;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.WebComponents;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.Web.Plots.Elements;
using JoinRpg.Web.Plots.Folders;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace JoinRpg.Web.Plots.Test;

/// <summary>
/// Форма создания и правки сюжета: что уходит на сервер, куда ведёт сохранение, как показываются ошибки.
/// </summary>
public class PlotFolderEditFormTest : BunitContext
{
    private static readonly ProjectIdentification ProjectId = new(1);
    private static readonly PlotFolderIdentification FolderId = new(ProjectId, 5);

    private const string ListUri = "https://localhost/1/plots";
    private const string FolderUri = "https://localhost/1/plots/edit?plotFolderId=5";

    private readonly RecordingClient client = new();

    public PlotFolderEditFormTest()
    {
        Services.AddSingleton<IPlotClient>(client);
        Services.AddSingleton<IPlotUriLocator>(new FakePlotUriLocator());
        Services.AddSingleton<IUriLocator<PlotFolderIdentification>>(new FakePlotFolderUriLocator());
        _ = Services.AddJoinRpgWebComponents();
        Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        JSInterop.Mode = JSRuntimeMode.Loose;
        // Форма на JoinEditForm: до загрузки WASM ввод загейчен, проверяем интерактивный режим.
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
    }

    private static PlotFolderFormViewModel EditModel(bool isActive = true) => new()
    {
        ProjectId = ProjectId,
        PlotFolderId = FolderId,
        PlotFolderTitleAndTags = "Интриги #мордор",
        Summary = "Заговор",
        TodoField = "дописать",
        IsActive = isActive,
    };

    private IRenderedComponent<PlotFolderEditForm> RenderForm(PlotFolderFormViewModel model)
        => Render<PlotFolderEditForm>(p => p.Add(x => x.Model, model));

    private BunitNavigationManager Navigation => Services.GetRequiredService<BunitNavigationManager>();

    private static string SubmitLabel(IRenderedComponent<PlotFolderEditForm> cut)
        => cut.Find("button[type=submit]").TextContent.Trim();

    [Fact]
    public void Create_SendsInputAndGoesToList()
    {
        var cut = RenderForm(new PlotFolderFormViewModel { ProjectId = ProjectId });
        SubmitLabel(cut).ShouldEndWith("Создать сюжет");

        cut.Find("input").Change("Новый сюжет #тег");
        cut.Find("textarea[name$=Summary]").Change("Заговор **эльфов**");
        cut.Find("textarea[name$=TodoField]").Change("придумать финал");
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Navigation.Uri.ShouldBe(ListUri));
        var created = client.Created.ShouldHaveSingleItem();
        created.PlotFolderTitleAndTags.ShouldBe("Новый сюжет #тег");
        created.Summary.ShouldBe("Заговор **эльфов**");
        created.TodoField.ShouldBe("придумать финал");
        client.Updated.ShouldBeEmpty();
    }

    /// <summary>Адрес страницы после правки не меняется, поэтому без полной загрузки заголовок и теги останутся старыми.</summary>
    [Fact]
    public void Edit_UpdatesAndReloadsSamePage()
    {
        Navigation.NavigateTo(FolderUri);
        var model = EditModel();
        var cut = RenderForm(model);
        SubmitLabel(cut).ShouldEndWith("Сохранить");

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => client.Updated.ShouldBe([model]));
        Navigation.Uri.ShouldBe(FolderUri);
        Navigation.History.Count.ShouldBe(2);
        Navigation.History.ShouldAllBe(entry => entry.Uri == FolderUri || entry.Uri == "/1/plots/edit?plotFolderId=5");
        Navigation.History.Count(entry => entry.Options.ForceLoad).ShouldBe(1);
        client.Created.ShouldBeEmpty();
    }

    [Fact]
    public void Edit_DeletedFolder_OffersRestore()
    {
        var model = EditModel(isActive: false);
        var cut = RenderForm(model);
        SubmitLabel(cut).ShouldEndWith("Восстановить");

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => client.Updated.ShouldBe([model]));
    }

    /// <summary>Форма едет в остров по JSON: режим и признак удалённого сюжета должны доехать.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Model_SurvivesJsonRoundTrip(bool creating)
    {
        var model = creating ? new PlotFolderFormViewModel { ProjectId = ProjectId } : EditModel(isActive: false);

        var copy = JsonSerializer.Deserialize<PlotFolderFormViewModel>(JsonSerializer.Serialize(model)).ShouldNotBeNull();

        copy.ShouldBeEquivalentTo(model);
    }

    [Fact]
    public void EmptyTitle_NotSentAndErrorShown()
    {
        var cut = RenderForm(new PlotFolderFormViewModel { ProjectId = ProjectId });

        cut.Find("form").Submit();

        cut.Markup.ShouldContain("Необходимо указать название сюжета");
        client.Created.ShouldBeEmpty();
    }

    [Fact]
    public void ServerRefusal_ShownAsIs_CanSubmitAgain()
    {
        const string refusal = "Необходимо указать название сюжета, а не только теги";
        client.FailWith = new ServerProblemException(refusal);
        var cut = RenderForm(EditModel());

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => cut.Find(".join-alert").TextContent.Trim().ShouldBe(refusal));
        Navigation.History.ShouldBeEmpty();

        client.FailWith = null;
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => client.Updated.Count.ShouldBe(1));
        cut.FindAll(".join-alert").ShouldBeEmpty();
    }

    [Fact]
    public void UnexpectedError_GenericTextShown()
    {
        client.FailWith = new HttpRequestException("Response status code does not indicate success: 502 (Bad Gateway).");
        var cut = RenderForm(EditModel());

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Не удалось сохранить сюжет"));
        cut.Markup.ShouldNotContain("Bad Gateway");
    }

    /// <summary>Браузер уходит со страницы не сразу — повторная отправка не должна создать второй сюжет.</summary>
    [Fact]
    public void RepeatSubmit_CreatesOnce()
    {
        client.Pending = new TaskCompletionSource();
        var cut = RenderForm(new PlotFolderFormViewModel { ProjectId = ProjectId, PlotFolderTitleAndTags = "Сюжет" });

        cut.Find("form").Submit();
        cut.Find("form").Submit();
        client.Pending.SetResult();
        cut.WaitForAssertion(() => Navigation.Uri.ShouldBe(ListUri));
        cut.Find("form").Submit();

        client.Created.Count.ShouldBe(1);
    }

    private sealed class RecordingClient : IPlotClient
    {
        public Exception? FailWith { get; set; }
        public TaskCompletionSource? Pending { get; set; }
        public List<PlotFolderFormViewModel> Created { get; } = [];
        public List<PlotFolderFormViewModel> Updated { get; } = [];

        public async Task<PlotFolderIdentification> CreatePlotFolder(PlotFolderFormViewModel model)
        {
            await Complete();
            Created.Add(model);
            return new PlotFolderIdentification(ProjectId, 42);
        }

        public async Task UpdatePlotFolder(PlotFolderFormViewModel model)
        {
            await Complete();
            Updated.Add(model);
        }

        private async Task Complete()
        {
            if (Pending is not null)
            {
                await Pending.Task;
            }
            if (FailWith is not null)
            {
                throw FailWith;
            }
        }

        public Task<PlotFolderDto[]> GetPlotFoldersList(ProjectIdentification projectId) => throw new NotSupportedException();
        public Task CreatePlotElement(PlotElementCreateViewModel model) => throw new NotSupportedException();
        public Task UpdatePlotElement(PlotElementEditViewModel model) => throw new NotSupportedException();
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
        public Uri GetListUri(ProjectIdentification projectId) => new($"https://localhost/{projectId.Value}/plots");
        public Uri GetElementInFolderUri(PlotElementIdentification elementId) => throw new NotSupportedException();
        public Uri GetEditElementUri(PlotElementIdentification elementId) => throw new NotSupportedException();
        public Uri GetCopyElementUri(PlotElementIdentification elementId) => throw new NotSupportedException();
        public Uri GetVersionUri(PlotVersionIdentification versionId) => throw new NotSupportedException();
        public Uri GetPrintVersionUri(PlotVersionIdentification versionId) => throw new NotSupportedException();
    }
}
