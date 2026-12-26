using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.WebPortal.Managers.Plots;
using JoinRpg.XGameApi.Contract;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace JoinRpg.Mcp;

/// <summary>Чтение сюжетов и вводных (ADR035).</summary>
[McpServerToolType]
public sealed class PlotMcpTools(
    IPlotApiViewService plotApiViewService,
    McpAuthContext authContext)
{
    internal const int MaxPlotsPerCall = 5;
    internal const int MaxElementsPerCall = 20;

    /// <summary>Сколько вводных с подробностями отдаёт get_plots на все сюжеты сразу.</summary>
    internal const int MaxElementsInPlots = 50;

    /// <summary>
    /// Пустые поля в ответ не попадают: у вводной их много, а место в контексте модели дорого.
    /// Сам SDK пишет <c>null</c> явно, остальные инструменты пока так и отвечают.
    /// </summary>
    internal static JsonSerializerOptions SerializerOptions { get; } = new(McpJsonUtilities.DefaultOptions)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    [McpServerTool(Name = "search_plots", ReadOnly = true, Destructive = false, OpenWorld = false), Description(
        "Поиск сюжетов по названию, тегам и краткому содержанию; без условий — все сюжеты проекта. " +
        "Тексты вводных не просматриваются: если ничего не нашлось, это не значит, что такого сюжета нет. " +
        "Сюжеты конкретного персонажа или группы ищи через get_plots_for_target. " + ListFields)]
    public async Task<PlotSearchResult> SearchPlots(
        [Description("Id проекта")] int projectId,
        [Description(
            "Слова через пробел; должны найтись все. Регистр и е/ё не важны. Ищется часть слова, поэтому " +
            "бери основу без окончания («заговор», а не «заговоре») и пробуй синонимы")] string? query = null,
        [Description(
            "Any — все (по умолчанию); InWork — в работе: есть TODO, недоделанная вводная или вводных нет совсем; " +
            "Completed — доделанные")] PlotStatusFilterEnum? status = null,
        [Description(AfterDescription)] int? afterPlotFolderId = null)
    {
        authContext.EnsureProjectGranted(projectId);

        var project = new ProjectIdentification(projectId);
        try
        {
            return await plotApiViewService.SearchPlots(
                project,
                query,
                status ?? PlotStatusFilterEnum.Any,
                ToAfter(project, afterPlotFolderId));
        }
        catch (JoinRpgEntityNotFoundException) when (afterPlotFolderId is not null)
        {
            throw new McpException(
                $"В проекте {projectId} нет сюжета {afterPlotFolderId}. "
                + "В afterPlotFolderId передавай plotFolderId последнего сюжета из предыдущего ответа search_plots. "
                + "Если так и было, сюжет уже удалён — начни с первой страницы, без afterPlotFolderId.");
        }
    }

    [McpServerTool(Name = "get_plots_for_target", ReadOnly = true, Destructive = false, OpenWorld = false), Description(
        "Сюжеты, к которым привязан персонаж или группа: в них есть вводная, адресованная ему. Передай либо characterId, " +
        "либо characterGroupId. targetedElements — эти вводные; relation: Direct — адресована самому персонажу или " +
        "самой группе, ViaGroup — группе, в которую он входит. Нет publishedVersion — игроки вводную не видят. " +
        "Упоминания в текстах привязкой не считаются, а у мастерских текстов (isMasterOnly) адресатов нет, поэтому здесь нет " +
        "ни тех, ни других: персонаж может действовать и в сюжетах, которых этот инструмент не вернул. " + ListFields)]
    public async Task<PlotsForTarget> GetPlotsForTarget(
        [Description("Id проекта")] int projectId,
        [Description("Id персонажа: вводные, адресованные ему и всем группам, в которые он входит")] int? characterId = null,
        [Description(
            "Id группы персонажей (или спецгруппы поля/варианта) из get_project_overview: вводные, адресованные ей и её " +
            "надгруппам, то есть общие для всех персонажей группы. Вводные подгрупп и отдельных персонажей сюда не входят")]
        int? characterGroupId = null,
        [Description(AfterDescription)] int? afterPlotFolderId = null)
    {
        authContext.EnsureProjectGranted(projectId);

        var project = new ProjectIdentification(projectId);
        var after = ToAfter(project, afterPlotFolderId);
        try
        {
            return (characterId, characterGroupId) switch
            {
                ({ } character, null) => await plotApiViewService.GetPlotsForTarget(new CharacterIdentification(project, character), after),
                (null, { } group) => await plotApiViewService.GetPlotsForTarget(new CharacterGroupIdentification(project, group), after),
                _ => throw new McpException("Передай что-то одно: characterId или characterGroupId."),
            };
        }
        catch (JoinRpgEntityNotFoundException)
        {
            throw new McpException(
                $"В проекте {projectId} нет указанного персонажа или группы"
                + (after is null ? ". " : $", либо к ним не привязан сюжет {afterPlotFolderId} из afterPlotFolderId. ")
                + "Id персонажей бери из search_characters или list_characters, id групп — из get_project_overview"
                + (after is null ? "." : ", afterPlotFolderId — из предыдущего ответа с тем же персонажем или группой. "
                    + "Если так и было, сюжет уже отвязан или удалён — начни с первой страницы, без afterPlotFolderId."));
        }
    }

    private const string ListFields =
        "Возвращает по 20 сюжетов в порядке, заданном мастерами; totalCount — сколько нашлось всего. " +
        "Если hasMore = true, есть ещё: повтори вызов, передав в afterPlotFolderId id последнего сюжета из ответа. " +
        "summary — краткое содержание, написанное мастерами: по нему выбирай, какие сюжеты читать. Если его нет, мастера " +
        "его не заполнили — о чём сюжет, видно только из get_plots. summaryTruncated — оно обрезано, целиком есть в get_plots.";

    private const string AfterDescription =
        "Вернуть сюжеты, которые идут после сюжета с этим id; без него — с начала списка";

    private static PlotFolderIdentification? ToAfter(ProjectIdentification projectId, int? afterPlotFolderId)
        => afterPlotFolderId is { } id ? new PlotFolderIdentification(projectId, id) : null;

    // plotFolderIds — именно List<int>: почему не массив и не интерфейс — см. CharacterMcpTools.GetCharacters.
    [McpServerTool(Name = "get_plots", ReadOnly = true, Destructive = false, OpenWorld = false), Description(
        "Сюжеты целиком по id: краткое содержание, TODO и последние версии всех вводных. Id бери из search_plots или get_plots_for_target. " +
        "Объём ответа ограничен 20 000 символов текста: у вводной с textOmitted = true текст не поместился (textLength — его длина в символах), " +
        "а вводные сверх 50 на ответ перечислены только номерами в moreElementIds. И то и другое читай через get_plot_elements. " +
        VersionFields)]
    public async Task<IReadOnlyCollection<McpPlotInfo>> GetPlots(
        [Description("Id проекта")] int projectId,
        [Description("Id сюжетов (plotFolderId) одного проекта, не больше 5")] List<int> plotFolderIds)
    {
        authContext.EnsureProjectGranted(projectId);
        EnsureCount(plotFolderIds, nameof(plotFolderIds), MaxPlotsPerCall);

        var plots = await plotApiViewService.GetPlots(new ProjectIdentification(projectId), plotFolderIds);

        int[] notFound = [.. plotFolderIds.Except(plots.Select(plot => plot.PlotFolderId))];
        if (notFound.Length > 0)
        {
            throw new McpException(
                $"В проекте {projectId} нет сюжетов с id: {string.Join(", ", notFound)}. "
                + "Проверь id через search_plots и повтори вызов без них.");
        }

        return McpPlotInfo.FromAll(plots);
    }

    [McpServerTool(Name = "get_plot_elements", ReadOnly = true, Destructive = false, OpenWorld = false), Description(
        "Вводные по id, в том числе старые версии. Без version — последняя. Чтобы узнать, что видят игроки, передай " +
        "version = publishedVersion; чтобы сравнить версии, запроси одну вводную дважды с разными version. " +
        "Объём ответа ограничен 20 000 символов текста: у вводной с textOmitted = true текст не поместился (textLength — его длина в символах), " +
        "запроси её отдельным вызовом. Первая вводная в списке отдаётся целиком всегда. " +
        VersionFields)]
    public async Task<IReadOnlyCollection<McpPlotElementInfo>> GetPlotElements(
        [Description("Id проекта")] int projectId,
        [Description("Вводные одного проекта, не больше 20: plotFolderId, plotElementId и, если нужна не последняя версия, version")]
        List<PlotElementRequest> elements)
    {
        authContext.EnsureProjectGranted(projectId);
        EnsureCount(elements, nameof(elements), MaxElementsPerCall);

        var project = new ProjectIdentification(projectId);
        var found = await plotApiViewService.GetPlotElements(project, elements);

        PlotElementRequest[] notFound = [.. elements.Where(request => !found.Any(element =>
            element.PlotFolderId == request.PlotFolderId && element.PlotElementId == request.PlotElementId && element.Version == (request.Version ?? element.LastVersion)))];
        if (notFound.Length > 0)
        {
            throw new McpException(await DescribeNotFound(project, notFound));
        }

        return McpPlotElementInfo.FromAll(found);
    }

    private const string VersionFields =
        "lastVersion и publishedVersion — номера версий, они идут подряд с 0. Нет publishedVersion — игроки вводную не видят; " +
        "publishedVersion меньше lastVersion — видят более старую версию; текст при этом мог и не измениться, проверь сравнением. " +
        "isMasterOnly — мастерский текст, игрокам он не показывается, пока мастера не опубликуют сюжет всей игры для всех. " +
        "isCompleted — мастера считают вводную доделанной. text — исходный markdown, mentions — кто в нём упомянут; " +
        "todo — заметка мастеров; modifiedAt — в UTC. text, todo, modifiedAt и modifiedBy относятся к версии version. " +
        "У вводной с elementType = RoleGrid текста нет: вместо него игрок видит сетку ролей. " +
        "Если поля нет в ответе, значение пустое. Мастерские тексты и todo не переноси в тексты для игроков.";

    /// <summary>Отличает отсутствующую вводную от отсутствующей версии.</summary>
    private async Task<string> DescribeNotFound(ProjectIdentification projectId, PlotElementRequest[] notFound)
    {
        var existing = (await plotApiViewService.GetPlotElements(
                projectId,
                [.. notFound.Select(request => new PlotElementRequest { PlotFolderId = request.PlotFolderId, PlotElementId = request.PlotElementId })]))
            .ToDictionary(element => (element.PlotFolderId, element.PlotElementId), element => element.LastVersion);

        var descriptions = notFound.Select(request => existing.TryGetValue((request.PlotFolderId, request.PlotElementId), out var lastVersion)
            ? $"у вводной {request.PlotElementId} нет версии {request.Version}, последняя — {lastVersion}"
            : $"в сюжете {request.PlotFolderId} нет вводной {request.PlotElementId}");

        return $"В проекте {projectId.Value} не найдено: {string.Join("; ", descriptions)}. "
            + "Id и номера версий бери из get_plots и get_plots_for_target.";
    }

    private static void EnsureCount<T>(List<T>? values, string name, int max)
    {
        if (values is not { Count: > 0 })
        {
            throw new McpException($"Не передан {name} — список обязателен. Отбери id через search_plots или get_plots_for_target.");
        }

        if (values.Count > max)
        {
            throw new McpException(
                $"В {name} передано {values.Count}, а за один вызов можно не больше {max}. Раздели список на несколько вызовов.");
        }
    }
}
