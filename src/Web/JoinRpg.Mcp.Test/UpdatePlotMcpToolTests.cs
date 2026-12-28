using JoinRpg.DataModel.Mocks;
using JoinRpg.Domain;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Services.Interfaces;
using JoinRpg.WebPortal.Managers.Plots;
using JoinRpg.XGameApi.Contract;
using ModelContextProtocol;

namespace JoinRpg.Mcp.Test;

public class UpdatePlotMcpToolTests
{
    private static readonly PlotFolderIdentification PlotId = new(1, 5);

    private readonly FakePlotApiViewService service = new();

    private PlotMcpTools CreateTools(string scopes = "joinrpg.read joinrpg.plots.write")
        => new(service, LinkMcpToolsTests.Locator, McpPersonalDataTests.CreateAuthContext("1", scopes));

    [Fact]
    public async Task ReturnsSavedPlotWithLink()
    {
        var plot = await CreateTools().UpdatePlot(PlotId, title: "Новое");

        plot.PlotFolderId.ShouldBe(PlotId);
        plot.Title.ShouldBe("Сохранённое");
        plot.Tags.ShouldBe(["двор"]);
        plot.Summary.ShouldBe("Содержание");
        plot.Todo.ShouldBe("Доделать");
        plot.Status.ShouldBe(PlotStatusEnum.InWork);
        plot.PlotUrl.ShouldBe("https://joinrpg.example/1/plots/edit?plotFolderId=5");
    }

    /// <summary>Не переданное и очищенное — разные вещи: первое сюжет не меняет, второе стирает.</summary>
    [Fact]
    public async Task PassesOnlyGivenFields_KeepingEmptyOnes()
    {
        _ = await CreateTools().UpdatePlot(PlotId, title: "Новое");
        service.LastCall.ShouldBe((PlotId, new PlotFolderChanges { Title = "Новое" }, PlotEditSource.Mcp));

        List<string> noTags = [];
        _ = await CreateTools().UpdatePlot(PlotId, tags: noTags, summary: "", todo: "");
        service.LastCall.ShouldBe((PlotId, new PlotFolderChanges { Tags = noTags, Summary = "", Todo = "" }, PlotEditSource.Mcp));
    }

    /// <summary>Запасной рубеж на случай, если проверка на уровне HTTP не сработала.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("joinrpg.read")]
    [InlineData("joinrpg.read joinrpg.characters.write joinrpg.comments.write")]
    public async Task WithoutScope_Throws(string scopes)
    {
        (await Should.ThrowAsync<McpException>(() => CreateTools(scopes).UpdatePlot(PlotId, title: "Новое")))
            .Message.ShouldContain("joinrpg.plots.write");
        service.LastCall.ShouldBeNull();
    }

    [Fact]
    public async Task ProjectNotGranted_Throws()
    {
        (await Should.ThrowAsync<McpException>(() => CreateTools().UpdatePlot(new(2, 5), title: "Новое")))
            .Message.ShouldContain("не предоставлен");
        service.LastCall.ShouldBeNull();
    }

    [Fact]
    public async Task NoFields_Throws()
    {
        (await Should.ThrowAsync<McpException>(() => CreateTools().UpdatePlot(PlotId)))
            .Message.ShouldBe("Сюжет не изменён: передай хотя бы одно из полей title, tags, summary, todo.");
        service.LastCall.ShouldBeNull();
    }

    public static TheoryData<Exception, string> Refusals => new()
    {
        { new JoinRpgEntityNotFoundException(5, "PlotFolder"), "сюжета PlotFolderId(1-5) нет, или он удалён" },
        // Нет самого проекта — частный случай «не найдено», а искать сюжет тогда бесполезно.
        { new ProjectNotFoundException(new(1)), "проект Project(1) не найден" },
        { new NoAccessToProjectException(new MockedProject().ProjectInfo, userId: 1), "нет права редактировать сюжеты" },
        // Заблокированный проект — частный случай неактивного, а объяснение у него своё.
        { new ProjectBlockedException(new(1)), "заблокирован" },
        { new ProjectDeactivatedException(new(1)), "в архиве" },
        { new FieldRequiredException("Название"), "название не может быть пустым" },
        { new JoinValidationException("Недопустимый тег «два слова»"), "Недопустимый тег «два слова»" },
    };

    /// <summary>Любое другое исключение SDK показал бы модели как «An error occurred», без причины.</summary>
    [Theory]
    [MemberData(nameof(Refusals))]
    public async Task DomainRefusal_ThrowsClearError(Exception refusal, string expected)
    {
        service.Refusal = refusal;

        var message = (await Should.ThrowAsync<McpException>(() => CreateTools().UpdatePlot(PlotId, title: "Новое"))).Message;

        message.ShouldStartWith("Сюжет не изменён: ");
        message.ShouldContain(expected);
    }

    /// <summary>Записанную правку нельзя выдать за отказ.</summary>
    [Fact]
    public async Task DeletedRightAfterSave_SaysThatChangesAreSaved()
    {
        service.DeletedAfterSave = true;

        (await Should.ThrowAsync<McpException>(() => CreateTools().UpdatePlot(PlotId, title: "Новое")))
            .Message.ShouldStartWith("Правка сохранена, но");
    }

    private sealed class FakePlotApiViewService : IPlotApiViewService
    {
        public bool DeletedAfterSave { get; set; }

        public (PlotFolderIdentification PlotFolderId, PlotFolderChanges Changes, PlotEditSource Source)? LastCall { get; private set; }

        public Exception? Refusal { get; set; }

        public Task<PlotInfo?> UpdatePlot(PlotFolderIdentification plotFolderId, PlotFolderChanges changes, PlotEditSource source)
        {
            if (Refusal is not null)
            {
                throw Refusal;
            }

            LastCall = (plotFolderId, changes, source);
            return Task.FromResult(DeletedAfterSave ? null : new PlotInfo
            {
                PlotFolderId = plotFolderId.PlotFolderId,
                Title = "Сохранённое",
                Summary = "Содержание",
                Todo = "Доделать",
                Tags = ["двор"],
                Status = PlotStatusEnum.InWork,
                Mentions = null,
                Elements = [],
            });
        }

        public Task<PlotSearchResult> SearchPlots(ProjectIdentification projectId, string? query, PlotStatusFilterEnum status, PlotFolderIdentification? after) => throw new NotSupportedException();
        public Task<PlotsForTarget> GetPlotsForTarget(CharacterIdentification characterId, PlotFolderIdentification? after) => throw new NotSupportedException();
        public Task<PlotsForTarget> GetPlotsForTarget(CharacterGroupIdentification characterGroupId, PlotFolderIdentification? after) => throw new NotSupportedException();
        public Task<PlotElementSearchResult> SearchPlotElements(ProjectIdentification projectId, string? query, CharacterIdentification? mentionedCharacterId, PlotElementIdentification? after) => throw new NotSupportedException();
        public Task<IReadOnlyCollection<PlotInfo>> GetPlots(ProjectIdentification projectId, IReadOnlyCollection<int> plotFolderIds) => throw new NotSupportedException();
        public Task<IReadOnlyCollection<PlotElementInfo>> GetPlotElements(ProjectIdentification projectId, IReadOnlyCollection<PlotElementRequest> elements) => throw new NotSupportedException();
    }
}
