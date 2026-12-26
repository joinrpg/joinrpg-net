using JoinRpg.Data.Interfaces.Plots;
using JoinRpg.DataModel.Mocks;
using JoinRpg.DataModel.Mocks.Fakes;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.Web.Models.Helpers;
using JoinRpg.Web.Models.Plot;

namespace JoinRpg.WebPortal.Models.Test;

/// <summary>
/// Страницу сюжета при опубликованных сюжетах видят и игроки, а форма уходит в разметку параметром острова:
/// мастерский TODO не должен попадать в модель тому, кому его нельзя видеть.
/// </summary>
public class EditPlotFolderViewModelTest
{
    private readonly MockedProject mock = new();

    private EditPlotFolderViewModel Create(int userId, bool isActive = true, params string[] tags)
        => new(Folder(isActive, tags, elements: []), JoinrpgMarkdownLinkRendererFactory.NoDirectives, new FakeCurrentUserAccessor(userId), uriService: null!, mock.ProjectInfo);

    private PlotFolderDetailsDto Folder(bool isActive, string[] tags, IReadOnlyList<PlotElementDetailsDto> elements)
    {
        return new PlotFolderDetailsDto(
            new PlotFolderIdentification(new ProjectIdentification(mock.Project.ProjectId), 7),
            "Интриги",
            TodoField: "дописать",
            MasterSummary: new MarkdownString("Заговор **эльфов**"),
            isActive,
            tags,
            elements);
    }

    private PlotElementDetailsDto Element(int? publishedVersion)
    {
        var folderId = new PlotFolderIdentification(new ProjectIdentification(mock.Project.ProjectId), 7);
        return new PlotElementDetailsDto(
            new PlotElementIdentification(folderId, 1),
            PlotElementType.RegularPlot,
            IsMasterOnly: false,
            IsActive: true,
            IsCompleted: false,
            publishedVersion,
            new TargetsInfo([], []),
            "Интриги",
            PlotFolderIsActive: true,
            new PlotElementVersionDto(0, new MarkdownString("Текст"), TodoField: "", DateTime.UtcNow, Author: null),
            LastVersionNumber: 0,
            LastVersionTodoField: "",
            PrevVersionModifiedAt: null,
            NextVersionModifiedAt: null,
            RolesListId: null);
    }

    [Fact]
    public void PlotEditor_GetsFilledForm()
    {
        var model = Create(mock.Master.UserId, tags: ["мордор", "гондор"]);
        var form = model.Form.ShouldNotBeNull();

        // В форме — исходный markdown; рядом с формой то же самое второй раз не показываем.
        form.Summary.ShouldBe("Заговор **эльфов**");
        model.SummaryHtml.ShouldBeNull();

        form.PlotFolderId.ShouldBe(new PlotFolderIdentification(new ProjectIdentification(mock.Project.ProjectId), 7));
        form.PlotFolderTitleAndTags.ShouldBe("Интриги #мордор #гондор");
        form.TodoField.ShouldBe("дописать");
        form.IsActive.ShouldBeTrue();
    }

    [Fact]
    public void DeletedFolder_FormOffersRestore()
        => Create(mock.Master.UserId, isActive: false).Form.ShouldNotBeNull().IsActive.ShouldBeFalse();

    [Fact]
    public void MasterWithoutPlotPermission_SeesTodoButNoForm()
    {
        var master = mock.CreateMaster();
        mock.Project.ProjectAcls.Single(acl => acl.UserId == master.UserId).CanManagePlots = false;
        mock.ReInitProjectInfo();

        var model = Create(master.UserId);

        model.Form.ShouldBeNull();
        model.HasMasterAccess.ShouldBeTrue();
        model.TodoField.ShouldBe("дописать");
        model.SummaryHtml.ShouldNotBeNull().ShouldContain("<strong>эльфов</strong>");
    }

    [Fact]
    public void Player_GetsNeitherFormNorTodo()
    {
        mock.Project.Details.PublishPlot = true;
        mock.ReInitProjectInfo();

        var model = Create(mock.Player.UserId);

        model.Form.ShouldBeNull();
        model.TodoField.ShouldBeEmpty();
    }

    /// <summary>
    /// Посторонний видит краткое содержание, только когда опубликован сюжет всей игры и сам сюжет не удалён.
    /// Опубликована ли вводная игрокам, значения не имеет. Одинаково на странице сюжета и в плоском списке.
    /// </summary>
    [Theory]
    [InlineData(true, true, 0, true)]
    [InlineData(true, true, null, true)]
    [InlineData(false, true, 0, false)]
    [InlineData(false, true, null, false)]
    [InlineData(true, false, 0, false)]
    [InlineData(true, false, null, false)]
    public void Player_SeesSummaryOnlyWhenGamePlotPublished(bool gamePlotPublished, bool folderActive, int? publishedVersion, bool visible)
    {
        mock.Project.Details.PublishPlot = gamePlotPublished;
        mock.ReInitProjectInfo();
        var folder = Folder(folderActive, tags: [], [Element(publishedVersion)]);
        var player = new FakeCurrentUserAccessor(mock.Player.UserId);
        var renderer = JoinrpgMarkdownLinkRendererFactory.NoDirectives;

        var page = new EditPlotFolderViewModel(folder, renderer, player, uriService: null!, mock.ProjectInfo);
        var flatItem = new PlotFolderListFullItemViewModel(folder, player, mock.ProjectInfo, renderer);

        (page.SummaryHtml is not null).ShouldBe(visible);
        (flatItem.SummaryHtml is not null).ShouldBe(visible);
    }
}
