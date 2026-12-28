using System.Text.Json;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.Services.Interfaces;
using JoinRpg.WebPortal.Managers.Plots;
using JoinRpg.XGameApi.Contract;
using ModelContextProtocol;

namespace JoinRpg.Mcp.Test;

public class PlotMcpToolsTests
{
    private const int Budget = McpTextBudget.MaxTextLength;

    private static readonly ProjectIdentification ProjectId = new(1);

    [Fact]
    public async Task Lists_EmptyOrTooLong_Throw()
    {
        var tools = CreateTools([]);

        (await Should.ThrowAsync<McpException>(() => tools.GetPlots([]))).Message.ShouldContain("plotFolderIds");
        (await Should.ThrowAsync<McpException>(() => tools.GetPlotElements([]))).Message.ShouldContain("elements");
        (await Should.ThrowAsync<McpException>(() => tools.GetPlotElements(null!))).Message.ShouldContain("elements");
        (await Should.ThrowAsync<McpException>(() => tools.GetPlotElements([null!]))).Message.ShouldContain("elements");
        (await Should.ThrowAsync<McpException>(() => tools.GetPlots(Plots([.. Enumerable.Range(1, PlotMcpTools.MaxPlotsPerCall + 1)]))))
            .Message.ShouldContain("не больше 5");
        (await Should.ThrowAsync<McpException>(
            () => tools.GetPlotElements([.. Enumerable.Range(1, PlotMcpTools.MaxElementsPerCall + 1).Select(id => Request(id))])))
            .Message.ShouldContain("не больше 20");
    }

    [Fact]
    public async Task GetPlots_UnknownIds_ThrowsAndListsThem()
        => (await Should.ThrowAsync<McpException>(() => CreateTools([CreatePlot(1)]).GetPlots(Plots(1, 777, 888))))
            .Message.ShouldContain("Не найдены сюжеты: PlotFolderId(1-777), PlotFolderId(1-888).");

    [Fact]
    public async Task GetPlotElements_TellsMissingVersionFromMissingElement()
    {
        var tools = CreateTools([CreatePlot(1, CreateElement(10, "Текст"))]);

        var error = await Should.ThrowAsync<McpException>(() => tools.GetPlotElements([Request(10), Request(10, version: 9), Request(777)]));

        error.Message.ShouldContain("у вводной PlotElementId(1-1-10) нет версии 9, последняя — 3");
        error.Message.ShouldContain("вводной PlotElementId(1-1-777) нет");
    }

    [Fact]
    public async Task GetPlots_TextOverBudget_IsOmitted_AndShorterOnesStillFit()
    {
        var plot = CreatePlot(1,
            CreateElement(10, new string('а', Budget - 100)),
            CreateElement(11, new string('б', 500)),
            CreateElement(12, "Короткий"));

        var elements = (await CreateTools([plot]).GetPlots(Plots(1))).ShouldHaveSingleItem().Elements;

        elements[0].Text.ShouldNotBeNull();
        elements[0].TextOmitted.ShouldBeNull();
        elements[1].Text.ShouldBeNull();
        elements[1].TextOmitted.ShouldBe(true);
        elements[1].TextLength.ShouldBe(500);
        elements[2].Text.ShouldBe("Короткий");
    }

    /// <summary>Шапки отдаются всегда, а вводным достаётся то, что осталось.</summary>
    [Fact]
    public async Task GetPlots_SummariesOfAllPlotsAreCountedFirst()
    {
        var first = CreatePlot(1, CreateElement(10, new string('а', 200)));
        var second = CreatePlot(2);
        second.Summary = new string('к', Budget - 100);

        var plots = (await CreateTools([first, second]).GetPlots(Plots(1, 2))).ToArray();

        plots[1].Summary.ShouldBe(second.Summary);
        plots[0].Elements.ShouldHaveSingleItem().TextOmitted.ShouldBe(true);
    }

    [Fact]
    public async Task GetPlots_TooManyElements_LeavesOnlyIdsOfTheRest()
    {
        var first = CreatePlot(1, [.. Enumerable.Range(1, PlotMcpTools.MaxElementsInPlots - 1).Select(id => CreateElement(id, "Текст"))]);
        var second = CreatePlot(2, CreateElement(101, "Текст", 2), CreateElement(102, "Текст", 2), CreateElement(103, "Текст", 2));

        var plots = (await CreateTools([first, second]).GetPlots(Plots(1, 2))).ToArray();

        plots[0].MoreElementIds.ShouldBeNull();
        plots[1].Elements.ShouldHaveSingleItem().PlotElementId.ShouldBe(new PlotElementIdentification(1, 2, 101));
        plots[1].MoreElementIds.ShouldBe([new PlotElementIdentification(1, 2, 102), new PlotElementIdentification(1, 2, 103)]);
    }

    /// <summary>Иначе вводную длиннее бюджета нельзя было бы прочитать ни одним инструментом.</summary>
    [Fact]
    public async Task GetPlotElements_FirstIsAlwaysWhole()
    {
        var huge = new string('а', Budget * 2);
        var tools = CreateTools([CreatePlot(1, CreateElement(10, huge), CreateElement(11, "Короткий"))]);

        (await tools.GetPlots(Plots(1))).Single().Elements[0].TextOmitted.ShouldBe(true);

        var elements = (await tools.GetPlotElements([Request(10), Request(11)])).ToArray();
        elements[0].Text.ShouldBe(huge);
        elements[1].TextOmitted.ShouldBe(true);
    }

    /// <summary>В MCP enum'ы и id уходят строками, а пустые поля не уходят вовсе: на этом построены описания инструментов.</summary>
    [Fact]
    public async Task Json_HasStringsAndNoEmptyFields()
    {
        var source = CreateElement(10, "Текст");
        source.TargetCharacters = [new CharacterReference { CharacterId = 20, CharacterName = "Граф" }];
        source.Mentions = new PlotMentions { Characters = [], Groups = [new GroupHeader { CharacterGroupId = 30, CharacterGroupName = "Двор" }] };
        source.ModifiedBy = new PlotVersionAuthor { UserId = 40, DisplayName = "Мастер" };
        source.RoleGridId = 50;

        var result = await CreateTools([CreatePlot(1, source)]).GetPlots(Plots(1));

        var plot = JsonSerializer.SerializeToElement(result, McpToolRegistration.SerializerOptions)[0];
        plot.GetProperty("plotFolderId").GetString().ShouldBe("PlotFolderId(1-1)");
        plot.GetProperty("status").GetString().ShouldBe("InWork");
        plot.TryGetProperty("summary", out _).ShouldBeFalse();
        var element = plot.GetProperty("elements")[0];
        element.GetProperty("plotElementId").GetString().ShouldBe("PlotElementId(1-1-10)");
        element.GetProperty("elementType").GetString().ShouldBe("RegularPlot");
        element.GetProperty("targetCharacters")[0].GetProperty("characterId").GetString().ShouldBe("CharacterId(1-20)");
        element.GetProperty("mentions").GetProperty("groups")[0].GetProperty("characterGroupId").GetString().ShouldBe("CharacterGroupId(1-30)");
        element.GetProperty("modifiedBy").GetProperty("userId").GetString().ShouldBe("UserId(40)");
        element.GetProperty("roleGridId").GetString().ShouldBe("ProjectRolesListId(1-50)");
        element.TryGetProperty("publishedVersion", out _).ShouldBeFalse();
        element.TryGetProperty("textOmitted", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task GetPlotsForTarget_NeedsExactlyOneTarget()
    {
        var tools = CreateTools([]);

        (await Should.ThrowAsync<McpException>(() => tools.GetPlotsForTarget())).Message.ShouldContain("что-то одно");
        (await Should.ThrowAsync<McpException>(() => tools.GetPlotsForTarget(new(1, 1), new(1, 1)))).Message.ShouldContain("что-то одно");
    }

    [Fact]
    public async Task UnknownTargetOrCursor_ExplainsWhereToTakeIds()
    {
        var tools = CreateTools([]);

        var character = (await Should.ThrowAsync<McpException>(() => tools.GetPlotsForTarget(characterId: new(1, 777)))).Message;
        character.ShouldContain("Персонажа CharacterId(1-777) нет");
        character.ShouldContain("search_characters");
        var group = (await Should.ThrowAsync<McpException>(() => tools.GetPlotsForTarget(characterGroupId: new(1, 777)))).Message;
        group.ShouldContain("Группы персонажей CharacterGroupId(1-777) нет");
        group.ShouldContain("get_project_groups");
        (await Should.ThrowAsync<McpException>(() => tools.SearchPlots(ProjectId, afterPlotFolderId: new(ProjectId, 777))))
            .Message.ShouldContain("Сюжета PlotFolderId(1-777) нет");
        (await Should.ThrowAsync<McpException>(() => tools.GetPlotsForTarget(characterId: new(1, 1), afterPlotFolderId: new(ProjectId, 555))))
            .Message.ShouldContain("не привязан сюжет PlotFolderId(1-555)");
    }

    [Fact]
    public async Task SearchPlotElements_ExplainsErrors()
    {
        var tools = CreateTools([]);

        (await Should.ThrowAsync<McpException>(() => tools.SearchPlotElements(ProjectId, " "))).Message.ShouldContain("mentionedCharacterId");
        (await Should.ThrowAsync<McpException>(() => tools.SearchPlotElements(ProjectId, mentionedCharacterId: new(1, 777))))
            .Message.ShouldContain("персонажа CharacterId(1-777) нет");
        (await Should.ThrowAsync<McpException>(() => tools.SearchPlotElements(ProjectId, "слово", afterPlotElementId: new(1, 5, 555))))
            .Message.ShouldContain("вводной PlotElementId(1-5-555) нет среди найденных");
        (await Should.ThrowAsync<McpException>(() => tools.SearchPlotElements(ProjectId, "слишком длинный")))
            .Message.ShouldContain("не больше 10 разных слов и 200 символов");
    }

    private static PlotMcpTools CreateTools(PlotInfo[] plots)
        => new(new FakePlotApiViewService(plots), LinkMcpToolsTests.Locator, McpPersonalDataTests.CreateAuthContext("1"));

    private static List<PlotFolderIdentification> Plots(params int[] ids) => [.. PlotFolderIdentification.FromList(ids, ProjectId)];

    private static McpPlotElementRequest Request(int id, int? version = null)
        => new() { PlotElementId = new PlotElementIdentification(1, 1, id), Version = version };

    private static PlotInfo CreatePlot(int id, params PlotElementInfo[] elements) => new()
    {
        PlotFolderId = id,
        Title = $"Сюжет {id}",
        Summary = null,
        Todo = null,
        Tags = [],
        Status = PlotStatusEnum.InWork,
        Mentions = null,
        Elements = elements,
    };

    private static PlotElementInfo CreateElement(int id, string text, int plotFolderId = 1) => new()
    {
        PlotElementId = id,
        PlotFolderId = plotFolderId,
        PlotTitle = "Сюжет",
        ElementType = PlotElementTypeEnum.RegularPlot,
        TargetCharacters = [],
        TargetGroups = [],
        IsMasterOnly = false,
        IsCompleted = false,
        LastVersion = 3,
        PublishedVersion = null,
        Version = 3,
        Text = text,
        Todo = null,
        ModifiedAt = new DateTime(2026, 1, 1),
        ModifiedBy = null,
        Mentions = null,
        RoleGridId = null,
        RoleGridName = null,
    };

    /// <summary>Знает только последние версии вводных.</summary>
    private sealed class FakePlotApiViewService(PlotInfo[] plots) : IPlotApiViewService
    {
        public Task<PlotSearchResult> SearchPlots(ProjectIdentification projectId, string? query, PlotStatusFilterEnum status, PlotFolderIdentification? after)
            => throw new JoinRpgEntityNotFoundException(after?.PlotFolderId ?? 0, "PlotFolder");

        public Task<PlotsForTarget> GetPlotsForTarget(CharacterIdentification characterId, PlotFolderIdentification? after)
            => throw new JoinRpgEntityNotFoundException(characterId.CharacterId, "Character");

        public Task<PlotsForTarget> GetPlotsForTarget(CharacterGroupIdentification characterGroupId, PlotFolderIdentification? after)
            => throw new JoinRpgEntityNotFoundException(characterGroupId.CharacterGroupId, "CharacterGroup");

        public Task<PlotElementSearchResult> SearchPlotElements(ProjectIdentification projectId, string? query, CharacterIdentification? mentionedCharacterId, PlotElementIdentification? after)
            => throw (query == "слишком длинный" ? new ArgumentException("", nameof(query)) : new JoinRpgEntityNotFoundException(after?.PlotElementId ?? 0, "PlotElement"));

        public Task<IReadOnlyCollection<PlotInfo>> GetPlots(ProjectIdentification projectId, IReadOnlyCollection<int> plotFolderIds)
            => Task.FromResult<IReadOnlyCollection<PlotInfo>>([.. plots.Where(plot => plotFolderIds.Contains(plot.PlotFolderId))]);

        public Task<IReadOnlyCollection<PlotElementInfo>> GetPlotElements(ProjectIdentification projectId, IReadOnlyCollection<PlotElementRequest> elements)
            => Task.FromResult<IReadOnlyCollection<PlotElementInfo>>([.. elements.SelectMany(request => plots
                .SelectMany(plot => plot.Elements)
                .Where(element => element.PlotFolderId == request.PlotFolderId
                    && element.PlotElementId == request.PlotElementId
                    && (request.Version ?? element.LastVersion) == element.Version))]);

        public Task<PlotInfo?> UpdatePlot(PlotFolderIdentification plotFolderId, PlotFolderChanges changes, PlotEditSource source)
            => throw new NotSupportedException("Правку проверяет UpdatePlotMcpToolTests");
    }
}
