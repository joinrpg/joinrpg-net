using JoinRpg.Common.PrimitiveTypes.Users;
using JoinRpg.Data.Interfaces.Plots;
using JoinRpg.DataModel.Mocks;
using JoinRpg.DataModel.Mocks.Fakes;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.Web.Models.Helpers;
using JoinRpg.Web.Models.Plot;
using JoinRpg.Web.Plots;

namespace JoinRpg.WebPortal.Models.Test.Plot;

/// <summary>Вводные сюжета тоже уходят в параметры острова, поэтому скрытое от не-мастера в модель не кладётся.</summary>
public class PlotElementListAccessTest
{
    private readonly MockedProject mock = new();

    [Fact]
    public void NonMaster_GetsOnlyVisibleElementsWithoutMasterData()
    {
        var element = ElementsFor(mock.Player.UserId).ShouldHaveSingleItem();

        element.Status.ShouldBe(PlotStatus.Completed);
        element.TodoField.ShouldBeEmpty();
        element.Author.ShouldBeNull();
        // Вводная «только для мастеров»: кому она адресована, панель не показывает.
        element.Target.CharacterTargets.ShouldBeEmpty();
    }

    [Fact]
    public void Master_GetsAllElements()
    {
        var elements = ElementsFor(mock.Master.UserId);

        elements.Select(e => e.Status).ShouldBe([PlotStatus.Completed, PlotStatus.InWork, PlotStatus.HasNewVersion, PlotStatus.Deleted]);
        elements.ShouldAllBe(e => e.TodoField == "Доделать" && e.Author != null && e.Target.CharacterTargets.Count == 1);
    }

    private IReadOnlyList<PlotElementListItemViewModel> ElementsFor(int userId)
    {
        var folderId = new PlotFolderIdentification(mock.ProjectInfo.ProjectId, 1);
        var folder = new PlotFolderDetailsDto(folderId, "Сюжет", TodoField: "", MasterSummary: null, IsActive: true, Tags: [],
            Elements:
            [
                Element(1, publishedVersion: 1, isMasterOnly: true),
                Element(2, publishedVersion: null),
                Element(3, publishedVersion: 0),
                Element(4, publishedVersion: 1, isActive: false),
            ]);
        return PlotElementListItemViewModel.FromFolder(
            folder, new FakeCurrentUserAccessor(userId), mock.ProjectInfo, JoinrpgMarkdownLinkRendererFactory.NoDirectives);

        PlotElementDetailsDto Element(int id, int? publishedVersion, bool isActive = true, bool isMasterOnly = false) => new(
            new PlotElementIdentification(folderId, id),
            PlotElementType.RegularPlot,
            isMasterOnly,
            isActive,
            IsCompleted: publishedVersion == 1,
            publishedVersion,
            new TargetsInfo([new CharacterTarget(new CharacterIdentification(folderId.ProjectId, 1), "Персонаж")], []),
            "Сюжет",
            new PlotElementVersionDto(1, new MarkdownString("Текст"), "Доделать", DateTime.UtcNow,
                new UserInfoHeader(new UserIdentification(mock.Master.UserId), new UserDisplayName("Мастер", null), Avatar: null)),
            LastVersionNumber: 1,
            LastVersionTodoField: "Доделать",
            PrevVersionModifiedAt: null,
            NextVersionModifiedAt: null,
            RolesListId: null);
    }
}
