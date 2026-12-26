using JoinRpg.DataModel.Mocks;
using JoinRpg.Domain;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.Services.Interfaces;
using JoinRpg.Web.Plots.Elements;
using JoinRpg.WebPortal.Managers.Plots;

namespace JoinRpg.WebPortal.Managers.Test.Plots;

/// <summary>Сохранение вводной из формы: права решает сервер, а поля, лишние для типа вводной, не уходят в сервис.</summary>
public class PlotViewServiceTest
{
    private readonly MockedProject mock = new();
    private readonly RecordingPlotService plotService = new();

    private ProjectIdentification ProjectId => new(mock.Project.ProjectId);

    private PlotViewService CreateService(int userId) => new(
        plotRepository: null!,
        plotService,
        new FakeProjectMetadataRepository(mock),
        new FakeCurrentUserAccessor(userId));

    private int MasterWithoutPlots()
    {
        var master = mock.CreateMaster("Без сюжетов");
        mock.Project.ProjectAcls.Single(acl => acl.UserId == master.UserId).CanManagePlots = false;
        mock.ReInitProjectInfo();
        return master.UserId;
    }

    // HasManageAccess нарочно врёт: это поле приходит с клиента, верить ему нельзя.
    private PlotElementEditViewModel EditForm() => new()
    {
        ProjectId = ProjectId,
        ElementId = new(ProjectId, 5, 7),
        Content = "Текст",
        TodoField = null!,
        HasManageAccess = true,
    };

    private PlotElementCreateViewModel CreateForm(PlotElementTypeView type) => new()
    {
        ProjectId = ProjectId,
        PlotFolderId = new(ProjectId, 5),
        HasPlotEditAccess = true,
        ElementType = type,
        Content = "Текст",
        IsMasterOnly = true,
        ProjectRolesListId = new(ProjectId, 9),
        PublishNow = true,
    };

    [Fact]
    public async Task Update_WithoutPlotPermission_OnlyTextChanged()
    {
        await CreateService(MasterWithoutPlots()).UpdatePlotElement(EditForm());

        plotService.Calls.ShouldBe(["EditText"]);
    }

    [Fact]
    public async Task Update_WithPlotPermission_WholeElementChanged()
    {
        await CreateService(mock.Master.UserId).UpdatePlotElement(EditForm());

        plotService.Calls.ShouldBe(["Edit masterOnly=False list="]);
    }

    /// <summary>Отказ в публикации — до создания, иначе повторная отправка формы создала бы дубль.</summary>
    [Fact]
    public async Task CreateAndPublish_WithoutPlotPermission_NothingCreated()
    {
        _ = await Should.ThrowAsync<NoAccessToProjectException>(
            () => CreateService(MasterWithoutPlots()).CreatePlotElement(CreateForm(PlotElementTypeView.RegularPlot)));

        plotService.Calls.ShouldBeEmpty();
    }

    /// <summary>Мастер переключал тип — в модели остались поля прежнего типа.</summary>
    [Theory]
    [InlineData(PlotElementTypeView.RegularPlot, "Create RegularPlot masterOnly=True list=", true)]
    [InlineData(PlotElementTypeView.Handout, "Create Handout masterOnly=False list=", false)]
    [InlineData(PlotElementTypeView.RoleGrid, "Create RoleGrid masterOnly=False list=9", true)]
    public async Task Create_SendsOnlyFieldsOfItsType(PlotElementTypeView type, string expected, bool published)
    {
        await CreateService(mock.Master.UserId).CreatePlotElement(CreateForm(type));

        plotService.Calls.ShouldBe(published ? [expected, "Publish"] : [expected]);
    }

    private sealed class RecordingPlotService : IPlotService
    {
        public List<string> Calls { get; } = [];

        public Task<PlotVersionIdentification> CreatePlotElement(PlotFolderIdentification plotFolderId, string content, string todoField,
            IReadOnlyCollection<CharacterGroupIdentification> targetGroups, IReadOnlyCollection<CharacterIdentification> targetChars, PlotElementType elementType, bool isMasterOnly,
            ProjectRolesListIdentification? projectRolesListId = null)
        {
            Calls.Add($"Create {elementType} masterOnly={isMasterOnly} list={projectRolesListId?.ProjectRolesListId}");
            return Task.FromResult(new PlotVersionIdentification(new PlotElementIdentification(plotFolderId, 1), 0));
        }

        public Task EditPlotElement(PlotElementIdentification plotelementid, string contents, string todoField,
            IReadOnlyCollection<CharacterGroupIdentification> targetGroups, IReadOnlyCollection<CharacterIdentification> targetChars, bool isMasterOnly,
            ProjectRolesListIdentification? projectRolesListId = null)
        {
            Calls.Add($"Edit masterOnly={isMasterOnly} list={projectRolesListId?.ProjectRolesListId}");
            return Task.CompletedTask;
        }

        public Task EditPlotElementText(PlotElementIdentification plotelementid, string content, string todoField)
        {
            Calls.Add("EditText");
            return Task.CompletedTask;
        }

        public Task PublishElementVersion(PlotVersionIdentification version, bool sendNotification, string? commentText)
        {
            Calls.Add("Publish");
            return Task.CompletedTask;
        }

        public Task<PlotFolderIdentification> CreatePlotFolder(ProjectIdentification projectId, string masterTitle, string todo, string? summary) => throw new NotSupportedException();
        public Task EditPlotFolder(PlotFolderIdentification plotFolderId, string plotFolderMasterTitle, string todoField, string? summary) => throw new NotSupportedException();
        public Task DeleteFolder(int projectId, int plotFolderId) => throw new NotSupportedException();
        public Task DeleteElement(PlotElementIdentification plotElementId) => throw new NotSupportedException();
        public Task UnPublishElement(PlotElementIdentification element) => throw new NotSupportedException();
        public Task<IReadOnlyList<PlotFolderIdentification>> ReorderPlots(PlotFolderIdentification plotFolderId, PlotFolderIdentification? afterPlotFolderId) => throw new NotSupportedException();
        public Task<IReadOnlyList<PlotElementIdentification>> ReorderPlotByChar(CharacterIdentification characterIdentification, PlotElementIdentification targetId, PlotElementIdentification? afterId) => throw new NotSupportedException();
        public Task<IReadOnlyList<PlotElementIdentification>> ReorderPlotElements(PlotElementIdentification plotElementId, PlotElementIdentification? afterPlotElementId) => throw new NotSupportedException();
    }
}
