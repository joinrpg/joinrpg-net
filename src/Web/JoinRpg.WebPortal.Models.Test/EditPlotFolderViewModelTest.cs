using JoinRpg.Data.Interfaces.Plots;
using JoinRpg.DataModel.Mocks;
using JoinRpg.DataModel.Mocks.Fakes;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Plots;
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
    {
        var folder = new PlotFolderDetailsDto(
            new PlotFolderIdentification(new ProjectIdentification(mock.Project.ProjectId), 7),
            "Интриги",
            TodoField: "дописать",
            MasterSummary: null,
            isActive,
            tags,
            Elements: []);
        // Вводных и текста в папке нет — рендерить ссылки нечего.
        return new EditPlotFolderViewModel(folder, linkRenderer: null!, new FakeCurrentUserAccessor(userId), uriService: null!, mock.ProjectInfo);
    }

    [Fact]
    public void PlotEditor_GetsFilledForm()
    {
        var form = Create(mock.Master.UserId, tags: ["мордор", "гондор"]).Form.ShouldNotBeNull();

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
}
