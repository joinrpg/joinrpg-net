using System.Reflection;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.WebComponents;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Web.Plots.Folders;
using JoinRpg.Web.ProjectCommon.Projects;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace JoinRpg.Web.Plots.Test;

public class PlotFolderListPanelTest : BunitContext
{
    /// <summary>
    /// Сюжет игры опубликован для всех, а в этом сюжете игрокам ничего не публиковали: посторонний всё равно видит
    /// сам сюжет. Что показывать, решает сервер, а не количество вводных (docs/plot-visibility.md).
    /// </summary>
    [Fact]
    public void NonMaster_SeesFolderWithoutVisibleElements()
    {
        Services.AddSingleton<IUriLocator<PlotFolderIdentification>>(new FakeFolderLocator());
        // Списку нужен только адрес кнопки «Добавить сюжет», а её без права править сюжеты нет.
        Services.AddSingleton(DispatchProxy.Create<IProjectUriLocator, UnusedProxy>());
        _ = Services.AddJoinRpgWebComponents();
        Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        JSInterop.Mode = JSRuntimeMode.Loose;
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));

        var projectId = new ProjectIdentification(1);
        var access = new PlotAccessArguments([], GamePlotPublishedToAll: true, ProjectLifecycleStatus.Archived);
        var item = new PlotFolderListItemViewModel(
            new PlotFolderIdentification(projectId, 5),
            "Интриги",
            ElementsCount: 0,
            TodoField: "",
            SummaryHtml: "<p>Заговор</p>",
            TagNames: [],
            Status: PlotStatus.InWork,
            PlotAccessArguments: access);

        var cut = Render<PlotFolderListPanel>(p => p.Add(x => x.Model, new PlotFolderListViewModel(projectId, [item], access, "Сюжеты")));

        var row = cut.FindAll("tbody tr").ShouldHaveSingleItem();
        row.TextContent.ShouldContain("Интриги");
        row.QuerySelector("join-collapsible-text p").ShouldNotBeNull().TextContent.ShouldBe("Заговор");
    }

    private sealed class FakeFolderLocator : IUriLocator<PlotFolderIdentification>
    {
        public Uri GetUri(PlotFolderIdentification target) => new($"https://example.org/plot/{target.PlotFolderId}");
    }

    public class UnusedProxy : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => throw new NotSupportedException();
    }
}
