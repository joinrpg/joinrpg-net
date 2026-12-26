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

/// <summary>
/// Краткое содержание в списке сюжетов: длинное раскрывается кнопкой, раскрытое переживает перестановку строк.
/// </summary>
public class PlotFolderSummaryTest : BunitContext
{
    private static readonly ProjectIdentification ProjectId = new(1);
    private static readonly PlotAccessArguments NoAccess = new([], GamePlotPublishedToAll: true, ProjectLifecycleStatus.Archived);

    public PlotFolderSummaryTest()
    {
        Services.AddSingleton<IUriLocator<PlotFolderIdentification>>(new FakeFolderLocator());
        Services.AddSingleton<IProjectUriLocator>(new UnusedProjectUriLocator());
        _ = Services.AddJoinRpgWebComponents();
        Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        JSInterop.Mode = JSRuntimeMode.Loose;
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
    }

    private static PlotFolderListItemViewModel Item(int id, PlotFolderSummaryViewModel? summary) => new(
        new PlotFolderIdentification(ProjectId, id),
        $"Сюжет {id}",
        ElementsCount: 1,
        TodoField: "",
        summary,
        TagNames: [],
        Status: PlotStatus.Completed,
        PlotAccessArguments: NoAccess);

    private IRenderedComponent<PlotFolderListPanel> RenderList(params PlotFolderListItemViewModel[] items)
        => Render<PlotFolderListPanel>(p => p.Add(x => x.Model, new PlotFolderListViewModel(ProjectId, items, NoAccess, "Сюжеты")));

    [Fact]
    public void LongText_ExpandsAndCollapses()
    {
        var cut = RenderList(Item(1, new("<p>Длинный <strong>текст</strong></p>", IsLong: true)));
        const string collapsed = "plot-folder-summary__text--collapsed";

        var text = cut.Find(".plot-folder-summary__text");
        text.QuerySelector("strong").ShouldNotBeNull();
        text.ClassList.ShouldContain(collapsed);
        var button = cut.Find("button");
        button.TextContent.Trim().ShouldBe("Показать полностью");
        button.GetAttribute("aria-expanded").ShouldBe("false");
        button.GetAttribute("aria-controls").ShouldBe(text.Id);

        button.Click();

        cut.Find(".plot-folder-summary__text").ClassList.ShouldNotContain(collapsed);
        cut.Find("button").TextContent.Trim().ShouldBe("Свернуть");
        cut.Find("button").GetAttribute("aria-expanded").ShouldBe("true");

        cut.Find("button").Click();

        cut.Find(".plot-folder-summary__text").ClassList.ShouldContain(collapsed);
        cut.Find("button").TextContent.Trim().ShouldBe("Показать полностью");
    }

    [Fact]
    public void ShortText_ShownInFullWithoutButton()
    {
        var cut = RenderList(Item(1, new("<p>Коротко</p>", IsLong: false)));

        cut.Find(".plot-folder-summary__text").ClassList.ShouldBe(["plot-folder-summary__text"]);
        cut.FindAll("button").ShouldBeEmpty();
    }

    [Fact]
    public void NoSummary_NoBlock() => RenderList(Item(1, summary: null)).FindAll(".plot-folder-summary").ShouldBeEmpty();

    /// <summary>Раскрытый текст остаётся раскрытым у своего сюжета, а не у того, кто встал на его место.</summary>
    [Fact]
    public async Task Expanded_SurvivesReorder()
    {
        var first = Item(1, new("<p>Первый</p>", IsLong: true));
        var second = Item(2, new("<p>Второй</p>", IsLong: true));
        var cut = RenderList(first, second);
        cut.FindAll("button")[0].Click();

        var row = cut.FindComponents<PlotFolderListItemRow>()[0];
        await cut.InvokeAsync(() => row.Instance.MoveItemsChanged.InvokeAsync([second, first]));

        cut.FindAll(".plot-folder-summary__text").Select(text => text.TextContent.Trim()).ShouldBe(["Второй", "Первый"]);
        cut.FindAll("button").Select(button => button.GetAttribute("aria-expanded")).ShouldBe(["false", "true"]);
    }

    private sealed class FakeFolderLocator : IUriLocator<PlotFolderIdentification>
    {
        public Uri GetUri(PlotFolderIdentification target) => new($"https://example.org/plot/{target.PlotFolderId}");
    }

    /// <summary>Списку нужен только адрес кнопки «Добавить сюжет», а её без права править сюжеты нет.</summary>
    private sealed class UnusedProjectUriLocator : IProjectUriLocator
    {
        public Uri GetMyClaimUri(ProjectIdentification projectId) => throw new NotSupportedException();
        public Uri GetAddClaimUri(ProjectIdentification projectId) => throw new NotSupportedException();
        public Uri GetCreatePlotUri(ProjectIdentification projectId) => throw new NotSupportedException();
        public Uri GetRolesListUri(ProjectIdentification projectId) => throw new NotSupportedException();
        public Uri GetCaptainCabinetUri(ProjectIdentification projectId) => throw new NotSupportedException();
        public Uri GetUnblockUri(ProjectIdentification projectId) => throw new NotSupportedException();
        public Uri GetCreateCharacterUri(ProjectIdentification projectId) => throw new NotSupportedException();
        public Uri GetMassMailUri(ProjectIdentification projectId, IReadOnlyCollection<ClaimIdentification> claimIds) => throw new NotSupportedException();
        public Uri GetPrintCharactersUri(ProjectIdentification projectId, IReadOnlyCollection<CharacterIdentification> characterIds) => throw new NotSupportedException();
        public Uri GetPrintBadgesUri(ProjectIdentification projectId, IReadOnlyCollection<CharacterIdentification> characterIds) => throw new NotSupportedException();
        public Uri GetPrintHandoutUri(ProjectIdentification projectId, IReadOnlyCollection<CharacterIdentification> characterIds) => throw new NotSupportedException();
        public Uri GetPrintStickersUri(ProjectIdentification projectId, IReadOnlyCollection<CharacterIdentification> characterIds) => throw new NotSupportedException();
        public Uri GetRoleGridEditUri(ProjectRolesListIdentification rolesListId) => throw new NotSupportedException();
        public Uri GetRoleGridPrintUri(ProjectRolesListIdentification rolesListId) => throw new NotSupportedException();
        public Uri GetClassicRoleGridPrintUri(ProjectIdentification projectId, CharacterGroupIdentification? groupId, bool hotOnly) => throw new NotSupportedException();
    }
}
