using JoinRpg.Data.Interfaces.Plots;
using JoinRpg.DataModel.Mocks;
using JoinRpg.DataModel.Mocks.Fakes;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.Web.Models.Helpers;
using JoinRpg.Web.Models.Plot;
using JoinRpg.Web.Plots;
using JoinRpg.Web.Plots.Folders;

namespace JoinRpg.WebPortal.Models.Test.Plot;

/// <summary>
/// Список сюжетов — параметр WebAssembly-острова и целиком попадает в исходник страницы, поэтому
/// важно не только что показано на экране, но и что лежит в модели.
/// </summary>
public class PlotFolderListViewModelBuilderTest
{
    private readonly MockedProject mock = new();

    private void PublishGamePlot()
    {
        mock.Project.Details.PublishPlot = true;
        mock.ReInitProjectInfo();
    }

    [Fact]
    public void NonMaster_DoesNotGetTodo()
    {
        PublishGamePlot();

        var item = BuildFor(mock.Player.UserId, Folder(todo: "Секрет", active: 2, visibleToAll: 1)).Folders.ShouldHaveSingleItem();

        item.TodoField.ShouldBeEmpty();
    }

    [Fact]
    public void GamePlotPublished_NonMasterGetsAllFoldersExceptDeleted()
    {
        PublishGamePlot();

        var model = BuildFor(
            mock.Player.UserId,
            Folder(id: 1, active: 1, visibleToAll: 0),
            Folder(id: 2, active: 1, visibleToAll: 1),
            Folder(id: 3, active: 0, visibleToAll: 0),
            Folder(id: 4, active: 1, visibleToAll: 1, isActive: false));

        model.Folders.Select(f => f.PlotFolderId.PlotFolderId).ShouldBe([1, 2, 3]);
    }

    /// <summary>Публикация вводной игрокам не открывает сюжет посторонним: это другое понятие.</summary>
    [Fact]
    public void GamePlotNotPublished_NonMasterGetsNoFolders()
        => BuildFor(mock.Player.UserId, Folder(active: 1, visibleToAll: 1)).Folders.ShouldBeEmpty();

    [Fact]
    public void Master_GetsTodoAndAllFoldersInGivenOrder()
    {
        var model = BuildFor(
            mock.Master.UserId,
            Folder(id: 3, todo: "Секрет", active: 1, visibleToAll: 0),
            Folder(id: 1, active: 0, visibleToAll: 0),
            Folder(id: 2, active: 1, visibleToAll: 1));

        model.Folders.Select(f => f.PlotFolderId.PlotFolderId).ShouldBe([3, 1, 2]);
        model.Folders.First().TodoField.ShouldBe("Секрет");
    }

    [Fact]
    public void ElementsCount_MasterSeesActive_NonMasterSeesVisibleToAll()
    {
        PublishGamePlot();
        var folder = Folder(active: 5, visibleToAll: 2);

        BuildFor(mock.Master.UserId, folder).Folders.Single().ElementsCount.ShouldBe(5);
        BuildFor(mock.Player.UserId, folder).Folders.Single().ElementsCount.ShouldBe(2);
    }

    [Theory]
    [InlineData(true, "", 1, false, PlotStatus.Completed)]
    [InlineData(true, " ", 1, false, PlotStatus.Completed)]
    [InlineData(true, "Доделать", 1, false, PlotStatus.InWork)]
    [InlineData(true, "", 1, true, PlotStatus.InWork)]
    // Пустая папка (или папка, где все вводные удалены) ещё не готова.
    [InlineData(true, "", 0, false, PlotStatus.InWork)]
    [InlineData(false, "", 1, false, PlotStatus.Deleted)]
    [InlineData(false, "Доделать", 1, true, PlotStatus.Deleted)]
    public void Status(bool isActive, string todo, int active, bool hasIncomplete, PlotStatus expected)
    {
        var folder = Folder(todo: todo, active: active, isActive: isActive, hasIncomplete: hasIncomplete);

        folder.Completed.ShouldBe(expected == PlotStatus.Completed);
        folder.InWork.ShouldBe(expected == PlotStatus.InWork);
        folder.GetStatus().ShouldBe(expected);
        BuildFor(mock.Master.UserId, folder).Folders.Single().Status.ShouldBe(expected);
    }

    /// <summary>Игрокам в сюжете не опубликовано ничего — на краткое содержание это не влияет.</summary>
    [Fact]
    public void GamePlotPublished_SummaryRenderedToHtmlForEveryone()
    {
        PublishGamePlot();
        var folder = Folder(visibleToAll: 0, summary: "Заговор **эльфов**");

        foreach (var userId in new[] { mock.Master.UserId, mock.Player.UserId })
        {
            var summary = BuildFor(userId, folder).Folders.Single().Summary.ShouldNotBeNull();
            summary.Html.Trim().ShouldBe("<p>Заговор <strong>эльфов</strong></p>");
            summary.IsLong.ShouldBeFalse();
        }
    }

    [Fact]
    public void DeletedFolder_SummaryOnlyForMaster()
    {
        PublishGamePlot();
        var folder = Folder(visibleToAll: 1, isActive: false, summary: "Секрет");

        BuildFor(mock.Master.UserId, folder).Folders.Single().Summary.ShouldNotBeNull();
        BuildFor(mock.Player.UserId, folder).Folders.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \n ")]
    [InlineData("<script>alert(1)</script>")]
    public void Summary_NothingToShow_IsNull(string? text)
        => BuildFor(mock.Master.UserId, Folder(summary: text)).Folders.Single().Summary.ShouldBeNull();

    [Theory]
    [InlineData("Одна строка", false)]
    [InlineData("Раз\n\nДва\n\nТри", false)]
    [InlineData("Раз\n\nДва\n\nТри\n\nЧетыре", true)]
    [InlineData("- раз\n- два\n- три\n- четыре", true)]
    [InlineData("![карта](https://example.com/map.png)", true)]
    public void Summary_IsLong(string text, bool expected)
        => BuildFor(mock.Master.UserId, Folder(summary: text)).Folders.Single().Summary.ShouldNotBeNull().IsLong.ShouldBe(expected);

    [Fact]
    public void Summary_LongParagraph_IsLong()
        => BuildFor(mock.Master.UserId, Folder(summary: string.Join(' ', Enumerable.Repeat("слово", 50))))
            .Folders.Single().Summary.ShouldNotBeNull().IsLong.ShouldBeTrue();

    private PlotFolderListViewModel BuildFor(int userId, params PlotFolderListItemDto[] folders)
        => PlotFolderListViewModelBuilder.ToPlotFolderListViewModel(
            folders, JoinrpgMarkdownLinkRendererFactory.NoDirectives, new FakeCurrentUserAccessor(userId), mock.ProjectInfo, "Сюжеты");

    private PlotFolderListItemDto Folder(
        int id = 1, string todo = "", int active = 1, int visibleToAll = 0, bool isActive = true, bool hasIncomplete = false, string? summary = null)
        => new(new PlotFolderIdentification(mock.ProjectInfo.ProjectId, id), $"Сюжет {id}", todo, summary is null ? null : new MarkdownString(summary), isActive, [], active, visibleToAll, hasIncomplete);
}
