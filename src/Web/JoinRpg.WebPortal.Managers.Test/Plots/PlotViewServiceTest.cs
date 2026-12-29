using JoinRpg.Data.Interfaces.Plots;
using JoinRpg.DataModel.Mocks;
using JoinRpg.Domain;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.Services.Interfaces;
using JoinRpg.Web.Plots.Elements;
using JoinRpg.Web.Plots.Folders;
using JoinRpg.WebPortal.Managers.Plots;

namespace JoinRpg.WebPortal.Managers.Test.Plots;

/// <summary>Сохранение вводной из формы: права решает сервер, а поля, лишние для типа вводной, не уходят в сервис.</summary>
public class PlotViewServiceTest
{
    private readonly MockedProject mock = new();
    private readonly RecordingPlotService plotService = new();
    private readonly FakePlotRepository plotRepository = new();

    private ProjectIdentification ProjectId => new(mock.Project.ProjectId);

    private PlotViewService CreateService(int userId) => new(
        plotRepository,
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

    private PlotElementEditViewModel EditForm(bool published, bool hasManageAccess) => new()
    {
        ProjectId = ProjectId,
        ElementId = new(ProjectId, 5, 7),
        Content = "Текст",
        TodoField = null!,
        HasPublishedVersion = published,
        HasManageAccess = hasManageAccess,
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

    /// <summary>Сохраняется ровно то, что форма давала менять; право на это проверяет сервис.</summary>
    [Theory]
    [InlineData(false, false, "Edit masterOnly=False list=")]
    [InlineData(false, true, "Edit masterOnly=False list=")]
    [InlineData(true, true, "Edit masterOnly=False list=")]
    [InlineData(true, false, "EditText")]
    public async Task Update_SavesWhatFormAllowedToEdit(bool published, bool hasManageAccess, string expected)
    {
        await CreateService(mock.Master.UserId).UpdatePlotElement(EditForm(published, hasManageAccess));

        plotService.Calls.ShouldBe([expected]);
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

    /// <summary>Форма сюжета шлёт теги в строке названия и все поля сразу: пустое стирает, а не «не менять».</summary>
    [Theory]
    [InlineData("Интриги #Двор #бал_2", "Интриги", new[] { "двор", "бал_2" })]
    [InlineData("Интриги", "Интриги", new string[0])]
    [InlineData("#двор", "", new[] { "двор" })]
    public async Task UpdateFolder_SplitsTitleAndTags_AndSendsAllFields(string titleAndTags, string title, string[] tags)
    {
        await CreateService(mock.Master.UserId).UpdatePlotFolder(new PlotFolderFormViewModel
        {
            ProjectId = ProjectId,
            PlotFolderId = new(ProjectId, 5),
            PlotFolderTitleAndTags = titleAndTags,
            Summary = null!,
            TodoField = null!,
        });

        var changes = plotService.FolderChanges.ShouldNotBeNull();
        changes.Title.ShouldBe(title);
        changes.Tags.ShouldBe(tags);
        changes.Summary.ShouldBe("");
        changes.Todo.ShouldBe("");
        changes.RestoreDeleted.ShouldBeTrue();
    }

    /// <summary>В форме — исходный markdown и теги в строке названия; удалённый сюжет открывается для восстановления.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetFolderForEdit_FillsForm(bool isActive)
    {
        var folderId = AddFolder(isActive);

        var form = await CreateService(mock.Master.UserId).GetPlotFolderForEdit(folderId);

        form.ProjectId.ShouldBe(ProjectId);
        form.PlotFolderId.ShouldBe(folderId);
        form.PlotFolderTitleAndTags.ShouldBe("Интриги #мордор #гондор");
        form.Summary.ShouldBe("Заговор **эльфов**");
        form.TodoField.ShouldBe("дописать");
        form.IsActive.ShouldBe(isActive);
    }

    [Fact]
    public async Task GetFolderForEdit_WithoutPlotPermission_Refused()
    {
        var folderId = AddFolder(isActive: true);

        _ = await Should.ThrowAsync<NoAccessToProjectException>(
            () => CreateService(MasterWithoutPlots()).GetPlotFolderForEdit(folderId));
    }

    [Fact]
    public async Task GetFolderForEdit_UnknownFolder_NotFound()
        => _ = await Should.ThrowAsync<JoinRpgEntityNotFoundException>(
            () => CreateService(mock.Master.UserId).GetPlotFolderForEdit(new(ProjectId, 404)));

    private PlotFolderIdentification AddFolder(bool isActive)
    {
        var folderId = new PlotFolderIdentification(ProjectId, 5);
        plotRepository.FolderDetails.Add(new PlotFolderDetailsDto(
            folderId,
            "Интриги",
            TodoField: "дописать",
            MasterSummary: new MarkdownString("Заговор **эльфов**"),
            isActive,
            ["мордор", "гондор"],
            Elements: []));
        return folderId;
    }

    private sealed class RecordingPlotService : IPlotService
    {
        public List<string> Calls { get; } = [];

        public PlotFolderChanges? FolderChanges { get; private set; }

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
        public Task UpdatePlotFolder(PlotFolderIdentification plotFolderId, PlotFolderChanges changes)
        {
            FolderChanges = changes;
            return Task.CompletedTask;
        }
        public Task DeleteFolder(int projectId, int plotFolderId) => throw new NotSupportedException();
        public Task DeleteElement(PlotElementIdentification plotElementId) => throw new NotSupportedException();
        public Task UnPublishElement(PlotElementIdentification element) => throw new NotSupportedException();
        public Task<IReadOnlyList<PlotFolderIdentification>> ReorderPlots(PlotFolderIdentification plotFolderId, PlotFolderIdentification? afterPlotFolderId) => throw new NotSupportedException();
        public Task<IReadOnlyList<PlotElementIdentification>> ReorderPlotByChar(CharacterIdentification characterIdentification, PlotElementIdentification targetId, PlotElementIdentification? afterId) => throw new NotSupportedException();
        public Task<IReadOnlyList<PlotElementIdentification>> ReorderPlotElements(PlotElementIdentification plotElementId, PlotElementIdentification? afterPlotElementId) => throw new NotSupportedException();
    }
}
