using JoinRpg.Data.Interfaces.Plots;
using JoinRpg.DataModel.Mocks;
using JoinRpg.Domain;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.Services.Interfaces;
using JoinRpg.WebPortal.Managers.Plots;

namespace JoinRpg.WebPortal.Managers.Test.Plots;

/// <summary>Пометка «Обновлено с помощью ИИ-ассистента»: когда сервер её ставит (ADR012 §6).</summary>
public class PlotApiViewServiceUpdateTests
{
    private const string Mark = "Обновлено с помощью ИИ-ассистента";

    private readonly MockedProject mock = new();
    private readonly FakePlotRepository repository = new();
    private readonly RecordingPlotService plotService = new();

    private PlotFolderIdentification PlotId => new(mock.ProjectInfo.ProjectId, 1);

    private PlotApiViewService CreateService(int? userId = null) => new(
        repository,
        new FakeCharacterInfoRepository(mock),
        new FakeProjectMetadataRepository(mock),
        new FakeCurrentUserAccessor(userId ?? mock.Master.UserId),
        plotService);

    /// <returns>Что ушло в доменный сервис.</returns>
    private async Task<PlotFolderChanges> Update(string? current, PlotFolderChanges changes, PlotEditSource source = PlotEditSource.Mcp)
    {
        repository.FolderDetails.Add(new PlotFolderDetailsDto(
            PlotId, "Сюжет", "", current is null ? null : new MarkdownString(current), IsActive: true, [], []));
        _ = await CreateService().UpdatePlot(PlotId, changes, source);
        return plotService.LastChanges.ShouldNotBeNull();
    }

    private async Task<string?> UpdateSummary(string? current, string? summary)
        => (await Update(current, new PlotFolderChanges { Summary = summary, Todo = "Дописать" })).Summary;

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Старое")]
    [InlineData(Mark + "\n\nСтарое")]
    // Не в первой строке — не пометка.
    [InlineData("Старое\n" + Mark)]
    public async Task ChangedSummary_GetsMark(string? current)
        => (await UpdateSummary(current, "\n Новое\n\nВторой абзац ")).ShouldBe(Mark + "\n\nНовое\n\nВторой абзац");

    [Theory]
    [InlineData("Новое\n" + Mark)]
    [InlineData(Mark + ": исправлена завязка\nНовое")]
    public async Task SimilarText_IsNotMark(string summary)
        => (await UpdateSummary("Старое", summary)).ShouldBe($"{Mark}\n\n{summary}");

    [Theory]
    [InlineData(Mark + "\n\nНовое")]
    [InlineData("\r\n  \r\n" + Mark + "\r\n\r\nНовое")]
    [InlineData("*" + Mark + "*\n\nНовое")]
    [InlineData("**" + Mark + ".**\n\nНовое")]
    [InlineData("_" + Mark + "_.\nНовое")]
    [InlineData("> " + Mark + "\n\nНовое")]
    [InlineData("  обновлено  с помощью ии-ассистента. \nНовое")]
    public async Task AlreadyMarked_IsKeptAsIs(string summary)
        => (await UpdateSummary("Старое", summary)).ShouldBe(summary);

    /// <summary>Возвращается прежний текст: по нему доменный сервис поймёт, что менять нечего, и не тронет дату.</summary>
    [Theory]
    [InlineData("Старое", " Старое\n")]
    [InlineData("Раз\r\nДва", "Раз\nДва")]
    [InlineData(Mark + "\n\nСтарое", Mark + "\n\nСтарое ")]
    [InlineData(Mark + "\n\nСтарое", "Старое")]
    [InlineData("*" + Mark + ".*\r\n\r\nРаз\r\nДва", "Раз\nДва")]
    // Модель сама дописала пометку к прежнему тексту.
    [InlineData("Старое", Mark + "\n\nСтарое")]
    [InlineData("*" + Mark + "*\n\nСтарое", Mark + "\nСтарое")]
    public async Task UnchangedSummary_IsNotTouched(string current, string summary)
        => (await UpdateSummary(current, summary)).ShouldBe(current);

    [Theory]
    [InlineData(Mark)]
    [InlineData("*" + Mark + "*\n\n ")]
    public async Task MarkWithoutText_ClearsSummary(string summary)
        => (await UpdateSummary(Mark + "\n\nСтарое", summary)).ShouldBe("");

    [Theory]
    [InlineData(PlotEditSource.Mcp)]
    [InlineData(PlotEditSource.XGameApi)]
    public async Task DeletedRightAfterSave_ReturnsNull(PlotEditSource source)
    {
        (await CreateService().UpdatePlot(PlotId, new PlotFolderChanges { Todo = "Дописать" }, source)).ShouldBeNull();
        plotService.LastChanges.ShouldNotBeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \n")]
    public async Task ClearedOrOmittedSummary_GetsNoMark(string? summary)
        => (await UpdateSummary("Старое", summary)).ShouldBe(summary);

    /// <summary>Непустое TODO сделало бы сюжет незавершённым.</summary>
    [Fact]
    public async Task OtherFields_NeverGetMark()
    {
        string[] tags = ["двор"];

        var changes = await Update("Старое", new PlotFolderChanges { Title = "Новое", Tags = tags, Summary = "Новое", Todo = "" });

        changes.ShouldBe(new PlotFolderChanges { Title = "Новое", Tags = tags, Summary = Mark + "\n\nНовое", Todo = "" });
    }

    [Fact]
    public async Task XGameApi_GetsNoMark()
    {
        var changes = new PlotFolderChanges { Summary = "Новое" };

        (await Update("Старое", changes, PlotEditSource.XGameApi)).ShouldBeSameAs(changes);
    }

    /// <summary>Теги приходят отдельным полем: оставшийся в названии форма сайта потом превратила бы в тег.</summary>
    [Theory]
    [InlineData(PlotEditSource.Mcp)]
    [InlineData(PlotEditSource.XGameApi)]
    public async Task TagInTitle_Refused(PlotEditSource source)
    {
        (await Should.ThrowAsync<JoinValidationException>(
            () => CreateService().UpdatePlot(PlotId, new PlotFolderChanges { Title = "Заговор #Двор" }, source)))
            .Message.ShouldContain("tags");

        plotService.LastChanges.ShouldBeNull();
    }

    /// <summary>Прежний текст читается раньше доменного сервиса, поэтому и проверка нужна раньше.</summary>
    [Fact]
    public async Task WithoutPermissionOrInArchive_Refused()
    {
        var restricted = mock.CreateMaster("Без сюжетов");
        mock.Project.ProjectAcls.Single(acl => acl.UserId == restricted.UserId).CanManagePlots = false;
        mock.ReInitProjectInfo();
        var changes = new PlotFolderChanges { Summary = "Новое" };

        _ = await Should.ThrowAsync<NoAccessToProjectException>(
            () => CreateService(restricted.UserId).UpdatePlot(PlotId, changes, PlotEditSource.Mcp));
        _ = await Should.ThrowAsync<NoAccessToProjectException>(
            () => CreateService(mock.Player.UserId).UpdatePlot(PlotId, changes, PlotEditSource.Mcp));

        mock.Project.Active = false;
        mock.Project.IsAcceptingClaims = false;
        mock.ReInitProjectInfo();
        _ = await Should.ThrowAsync<ProjectDeactivatedException>(() => CreateService().UpdatePlot(PlotId, changes, PlotEditSource.Mcp));

        plotService.LastChanges.ShouldBeNull();
    }

    private sealed class RecordingPlotService : IPlotService
    {
        public PlotFolderChanges? LastChanges { get; private set; }

        public Task UpdatePlotFolder(PlotFolderIdentification plotFolderId, PlotFolderChanges changes)
        {
            LastChanges = changes;
            return Task.CompletedTask;
        }

        public Task<PlotVersionIdentification> CreatePlotElement(PlotFolderIdentification plotFolderId, string content, string todoField,
            IReadOnlyCollection<CharacterGroupIdentification> targetGroups, IReadOnlyCollection<CharacterIdentification> targetChars, PlotElementType elementType, bool isMasterOnly,
            ProjectRolesListIdentification? projectRolesListId = null) => throw new NotSupportedException();
        public Task EditPlotElement(PlotElementIdentification plotelementid, string contents, string todoField,
            IReadOnlyCollection<CharacterGroupIdentification> targetGroups, IReadOnlyCollection<CharacterIdentification> targetChars, bool isMasterOnly,
            ProjectRolesListIdentification? projectRolesListId = null) => throw new NotSupportedException();
        public Task EditPlotElementText(PlotElementIdentification plotelementid, string content, string todoField) => throw new NotSupportedException();
        public Task PublishElementVersion(PlotVersionIdentification version, bool sendNotification, string? commentText) => throw new NotSupportedException();
        public Task<PlotFolderIdentification> CreatePlotFolder(ProjectIdentification projectId, string masterTitle, string todo, string? summary) => throw new NotSupportedException();
        public Task DeleteFolder(int projectId, int plotFolderId) => throw new NotSupportedException();
        public Task DeleteElement(PlotElementIdentification plotElementId) => throw new NotSupportedException();
        public Task UnPublishElement(PlotElementIdentification element) => throw new NotSupportedException();
        public Task<IReadOnlyList<PlotFolderIdentification>> ReorderPlots(PlotFolderIdentification plotFolderId, PlotFolderIdentification? afterPlotFolderId) => throw new NotSupportedException();
        public Task<IReadOnlyList<PlotElementIdentification>> ReorderPlotByChar(CharacterIdentification characterIdentification, PlotElementIdentification targetId, PlotElementIdentification? afterId) => throw new NotSupportedException();
        public Task<IReadOnlyList<PlotElementIdentification>> ReorderPlotElements(PlotElementIdentification plotElementId, PlotElementIdentification? afterPlotElementId) => throw new NotSupportedException();
    }
}
