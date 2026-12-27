using System.Text.Json;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.WebPortal.Managers.Plots;
using JoinRpg.XGameApi.Contract;
using ModelContextProtocol;

namespace JoinRpg.Mcp.Test;

public class PlotMcpToolsTests
{
    private const int Budget = McpTextBudget.MaxTextLength;

    [Fact]
    public async Task ProjectOutsideConsent_IsRejectedEverywhere()
    {
        var tools = CreateTools([CreatePlot(1)]);

        _ = await Should.ThrowAsync<McpException>(() => tools.SearchPlots(2));
        _ = await Should.ThrowAsync<McpException>(() => tools.GetPlotsForTarget(2, characterId: 1));
        _ = await Should.ThrowAsync<McpException>(() => tools.SearchPlotElements(2, "слово"));
        _ = await Should.ThrowAsync<McpException>(() => tools.GetPlots(2, [1]));
        _ = await Should.ThrowAsync<McpException>(() => tools.GetPlotElements(2, [Request(1)]));
    }

    [Fact]
    public async Task Lists_EmptyOrTooLong_Throw()
    {
        var tools = CreateTools([]);

        (await Should.ThrowAsync<McpException>(() => tools.GetPlots(1, []))).Message.ShouldContain("plotFolderIds");
        (await Should.ThrowAsync<McpException>(() => tools.GetPlotElements(1, []))).Message.ShouldContain("elements");
        (await Should.ThrowAsync<McpException>(() => tools.GetPlots(1, [.. Enumerable.Range(1, PlotMcpTools.MaxPlotsPerCall + 1)])))
            .Message.ShouldContain("не больше 5");
        (await Should.ThrowAsync<McpException>(
            () => tools.GetPlotElements(1, [.. Enumerable.Range(1, PlotMcpTools.MaxElementsPerCall + 1).Select(id => Request(id))])))
            .Message.ShouldContain("не больше 20");
    }

    [Fact]
    public async Task GetPlots_UnknownIds_ThrowsAndListsThem()
        => (await Should.ThrowAsync<McpException>(() => CreateTools([CreatePlot(1)]).GetPlots(1, [1, 777, 888])))
            .Message.ShouldContain("777, 888");

    [Fact]
    public async Task GetPlotElements_TellsMissingVersionFromMissingElement()
    {
        var tools = CreateTools([CreatePlot(1, CreateElement(10, "Текст"))]);

        var error = await Should.ThrowAsync<McpException>(() => tools.GetPlotElements(1, [Request(10), Request(10, version: 9), Request(777)]));

        error.Message.ShouldContain("у вводной 10 нет версии 9, последняя — 3");
        error.Message.ShouldContain("в сюжете 1 нет вводной 777");
    }

    [Fact]
    public async Task GetPlots_TextOverBudget_IsOmitted_AndShorterOnesStillFit()
    {
        var plot = CreatePlot(1,
            CreateElement(10, new string('а', Budget - 100)),
            CreateElement(11, new string('б', 500)),
            CreateElement(12, "Короткий"));

        var elements = (await CreateTools([plot]).GetPlots(1, [1])).ShouldHaveSingleItem().Elements;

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

        var plots = (await CreateTools([first, second]).GetPlots(1, [1, 2])).ToArray();

        plots[1].Summary.ShouldBe(second.Summary);
        plots[0].Elements.ShouldHaveSingleItem().TextOmitted.ShouldBe(true);
    }

    [Fact]
    public async Task GetPlots_TooManyElements_LeavesOnlyIdsOfTheRest()
    {
        var first = CreatePlot(1, [.. Enumerable.Range(1, PlotMcpTools.MaxElementsInPlots - 1).Select(id => CreateElement(id, "Текст"))]);
        var second = CreatePlot(2, CreateElement(101, "Текст"), CreateElement(102, "Текст"), CreateElement(103, "Текст"));

        var plots = (await CreateTools([first, second]).GetPlots(1, [1, 2])).ToArray();

        plots[0].MoreElementIds.ShouldBeNull();
        plots[1].Elements.ShouldHaveSingleItem().PlotElementId.ShouldBe(101);
        plots[1].MoreElementIds.ShouldBe([102, 103]);
    }

    /// <summary>Иначе вводную длиннее бюджета нельзя было бы прочитать ни одним инструментом.</summary>
    [Fact]
    public async Task GetPlotElements_FirstIsAlwaysWhole()
    {
        var huge = new string('а', Budget * 2);
        var tools = CreateTools([CreatePlot(1, CreateElement(10, huge), CreateElement(11, "Короткий"))]);

        (await tools.GetPlots(1, [1])).Single().Elements[0].TextOmitted.ShouldBe(true);

        var elements = (await tools.GetPlotElements(1, [Request(10), Request(11)])).ToArray();
        elements[0].Text.ShouldBe(huge);
        elements[1].TextOmitted.ShouldBe(true);
    }

    /// <summary>В MCP enum'ы уходят строками, а пустые поля не уходят вовсе: на этом построены описания инструментов.</summary>
    [Fact]
    public async Task Json_HasStringEnumsAndNoEmptyFields()
    {
        var result = await CreateTools([CreatePlot(1, CreateElement(10, "Текст"))]).GetPlots(1, [1]);

        var plot = JsonSerializer.SerializeToElement(result, McpToolRegistration.WithoutNullsSerializerOptions)[0];
        plot.GetProperty("status").GetString().ShouldBe("InWork");
        plot.TryGetProperty("summary", out _).ShouldBeFalse();
        var element = plot.GetProperty("elements")[0];
        element.GetProperty("elementType").GetString().ShouldBe("RegularPlot");
        element.TryGetProperty("publishedVersion", out _).ShouldBeFalse();
        element.TryGetProperty("textOmitted", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task GetPlotsForTarget_NeedsExactlyOneTarget()
    {
        var tools = CreateTools([]);

        (await Should.ThrowAsync<McpException>(() => tools.GetPlotsForTarget(1))).Message.ShouldContain("что-то одно");
        (await Should.ThrowAsync<McpException>(() => tools.GetPlotsForTarget(1, characterId: 1, characterGroupId: 1)))
            .Message.ShouldContain("что-то одно");
    }

    [Fact]
    public async Task UnknownTargetOrCursor_ExplainsWhereToTakeIds()
    {
        var tools = CreateTools([]);

        (await Should.ThrowAsync<McpException>(() => tools.GetPlotsForTarget(1, characterId: 777))).Message.ShouldContain("search_characters");
        (await Should.ThrowAsync<McpException>(() => tools.GetPlotsForTarget(1, characterGroupId: 777))).Message.ShouldContain("get_project_overview");
        (await Should.ThrowAsync<McpException>(() => tools.SearchPlots(1, afterPlotFolderId: 777))).Message.ShouldContain("нет сюжета 777");
        (await Should.ThrowAsync<McpException>(() => tools.GetPlotsForTarget(1, characterId: 1, afterPlotFolderId: 555))).Message.ShouldContain("не привязан сюжет 555");
    }

    [Fact]
    public async Task SearchPlotElements_ExplainsErrors()
    {
        var tools = CreateTools([]);

        (await Should.ThrowAsync<McpException>(() => tools.SearchPlotElements(1, " "))).Message.ShouldContain("mentionedCharacterId");
        (await Should.ThrowAsync<McpException>(() => tools.SearchPlotElements(1, mentionedCharacterId: 777)))
            .Message.ShouldContain("нет персонажа 777");
        (await Should.ThrowAsync<McpException>(() => tools.SearchPlotElements(1, "слово", afterPlotFolderId: 5, afterPlotElementId: 555)))
            .Message.ShouldContain("вводной 555 из сюжета 5 нет среди найденных");
        (await Should.ThrowAsync<McpException>(() => tools.SearchPlotElements(1, "слово", afterPlotElementId: 555)))
            .Message.ShouldContain("передавай вместе");
        (await Should.ThrowAsync<McpException>(() => tools.SearchPlotElements(1, "слишком длинный")))
            .Message.ShouldContain("не больше 10 разных слов и 200 символов");
    }

    private static PlotMcpTools CreateTools(PlotInfo[] plots)
        => new(new FakePlotApiViewService(plots), McpPersonalDataTests.CreateAuthContext("1"));

    private static PlotElementRequest Request(int id, int? version = null) => new() { PlotFolderId = 1, PlotElementId = id, Version = version };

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

    private static PlotElementInfo CreateElement(int id, string text) => new()
    {
        PlotElementId = id,
        PlotFolderId = 1,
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
                .Where(element => element.PlotElementId == request.PlotElementId && (request.Version ?? element.LastVersion) == element.Version))]);
    }
}
