using JoinRpg.Data.Interfaces.Plots;
using JoinRpg.DataModel.Mocks;
using JoinRpg.DataModel.Mocks.Fakes;
using JoinRpg.DomainTypes.Plots;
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

    [Fact]
    public void NonMaster_DoesNotGetTodo()
    {
        var item = BuildFor(mock.Player.UserId, Folder(todo: "Секрет", active: 2, published: 1)).Folders.ShouldHaveSingleItem();

        item.TodoField.ShouldBeEmpty();
    }

    [Fact]
    public void NonMaster_DoesNotGetFoldersWithoutPublishedElements()
    {
        var model = BuildFor(
            mock.Player.UserId,
            Folder(id: 1, active: 1, published: 0),
            Folder(id: 2, active: 1, published: 1),
            Folder(id: 3, active: 0, published: 0));

        model.Folders.Select(f => f.PlotFolderId.PlotFolderId).ShouldBe([2]);
    }

    [Fact]
    public void Master_GetsTodoAndAllFoldersInGivenOrder()
    {
        var model = BuildFor(
            mock.Master.UserId,
            Folder(id: 3, todo: "Секрет", active: 1, published: 0),
            Folder(id: 1, active: 0, published: 0),
            Folder(id: 2, active: 1, published: 1));

        model.Folders.Select(f => f.PlotFolderId.PlotFolderId).ShouldBe([3, 1, 2]);
        model.Folders.First().TodoField.ShouldBe("Секрет");
    }

    [Fact]
    public void ElementsCount_MasterSeesActive_NonMasterSeesPublished()
    {
        var folder = Folder(active: 5, published: 2);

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

    private PlotFolderListViewModel BuildFor(int userId, params PlotFolderListItemDto[] folders)
        => PlotFolderListViewModelBuilder.ToPlotFolderListViewModel(
            folders, new FakeCurrentUserAccessor(userId), mock.ProjectInfo, "Сюжеты");

    private PlotFolderListItemDto Folder(
        int id = 1, string todo = "", int active = 1, int published = 0, bool isActive = true, bool hasIncomplete = false)
        => new(new PlotFolderIdentification(mock.ProjectInfo.ProjectId, id), $"Сюжет {id}", todo, isActive, [], active, published, hasIncomplete);
}
