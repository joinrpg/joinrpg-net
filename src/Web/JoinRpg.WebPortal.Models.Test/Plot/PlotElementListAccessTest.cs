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
    public void GamePlotPublished_NonMasterGetsMasterTextsAndPublishedElementsWithoutMasterData()
    {
        PublishGamePlot();

        var elements = ElementsFor(mock.Player.UserId);

        // 1 — опубликованная вводная, 5 — мастерский текст, который игрокам не публиковали.
        elements.Select(e => e.PlotElementId).ShouldBe([1, 5]);
        elements.ShouldAllBe(e => e.Visible && e.TodoField == "" && e.Author == null);
        // Кому адресован мастерский текст, панель не показывает.
        elements[1].Target.CharacterTargets.ShouldBeEmpty();
    }

    /// <summary>Публикация вводной игрокам не открывает посторонним страницу сюжета: это другое понятие.</summary>
    [Fact]
    public void GamePlotNotPublished_NonMasterGetsNothing_EvenIfElementIsPublishedToPlayers()
        => ElementsFor(mock.Player.UserId).ShouldBeEmpty();

    [Fact]
    public void Master_GetsAllElements()
    {
        var elements = ElementsFor(mock.Master.UserId);

        elements.Select(e => e.Status).ShouldBe([PlotStatus.Completed, PlotStatus.InWork, PlotStatus.HasNewVersion, PlotStatus.Deleted, PlotStatus.InWork]);
        elements.ShouldAllBe(e => e.TodoField == "Доделать" && e.Author != null && e.Target.CharacterTargets.Count == 1);
    }

    private void PublishGamePlot()
    {
        mock.Project.Details.PublishPlot = true;
        mock.ReInitProjectInfo();
    }

    private IReadOnlyList<PlotElementListItemViewModel> ElementsFor(int userId)
    {
        var folderId = new PlotFolderIdentification(mock.ProjectInfo.ProjectId, 1);
        var folder = new PlotFolderDetailsDto(folderId, "Сюжет", TodoField: "", MasterSummary: null, IsActive: true, Tags: [],
            Elements:
            [
                Element(1, publishedVersion: 1),
                Element(2, publishedVersion: null),
                Element(3, publishedVersion: 0),
                Element(4, publishedVersion: 1, isActive: false),
                Element(5, publishedVersion: null, isMasterOnly: true),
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
            PlotFolderIsActive: true,
            new PlotElementVersionDto(1, new MarkdownString("Текст"), "Доделать", DateTime.UtcNow,
                new UserInfoHeader(new UserIdentification(mock.Master.UserId), new UserDisplayName("Мастер", null), Avatar: null)),
            LastVersionNumber: 1,
            LastVersionTodoField: "Доделать",
            PrevVersionModifiedAt: null,
            NextVersionModifiedAt: null,
            RolesListId: null);
    }
}
