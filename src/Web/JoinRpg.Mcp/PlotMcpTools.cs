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
        "Тексты вводных не просматриваются: по ним ищет search_plot_elements. " +
        "Сюжеты конкретного персонажа или группы ищи через get_plots_for_target. " + ListFields)]
    public async Task<PlotSearchResult> SearchPlots(
        [Description("Id проекта")] int projectId,
        [Description(
            QueryDescription)] string? query = null,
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
        "ни тех, ни других. Для персонажа вызови ещё search_plot_elements дважды: отдельно с mentionedCharacterId и отдельно с query — " +
        "основой имени (вместе они сужают поиск). Для группы ищи через query её название. " + ListFields)]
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

    private const string QueryDescription =
        "Слова через пробел; должны найтись все. Регистр и е/ё не важны. Ищется часть слова, поэтому " +
        "бери основу без окончания («заговор», а не «заговоре») и пробуй синонимы";

    private const string AfterDescription =
        "Вернуть сюжеты, которые идут после сюжета с этим id; без него — с начала списка";

    private static PlotFolderIdentification? ToAfter(ProjectIdentification projectId, int? afterPlotFolderId)
        => afterPlotFolderId is { } id ? new PlotFolderIdentification(projectId, id) : null;

    [McpServerTool(Name = "search_plot_elements", ReadOnly = true, Destructive = false, OpenWorld = false), Description(
        "Поиск по текстам вводных, в том числе мастерских. Задай query, mentionedCharacterId или оба: тогда вводная должна " +
        "подойти под оба условия. Просматриваются только последние версии: если у вводной опубликована более старая, " +
        "найденного в ней может не быть, и наоборот. " +
        "Возвращает по 20 вводных в порядке, заданном мастерами; totalCount — сколько нашлось всего. " +
        "Если hasMore = true, есть ещё: повтори вызов, передав в afterPlotFolderId и afterPlotElementId оба id последней вводной из ответа. " +
        "fragment — кусок вокруг первого найденного слова, а если слов в тексте нет — вокруг упоминания; fragmentPlace — откуда он: из текста (Text) или заметки мастеров (Todo). " +
        "Целиком вводную читай через get_plot_elements, textLength — длина её текста. " +
        "Нет publishedVersion — игроки вводную не видят. isMasterOnly — мастерский текст, адресатов у него нет. " +
        "Мастерские тексты и заметки не переноси в тексты для игроков.")]
    public async Task<PlotElementSearchResult> SearchPlotElements(
        [Description("Id проекта")] int projectId,
        [Description(QueryDescription + ". Все слова должны быть в одной вводной. Не больше 10 слов и 200 символов")] string? query = null,
        [Description(
            "Id персонажа, упомянутого в тексте ссылкой (%персонаж12 или %контакты12). Имя, написанное обычными словами, " +
            "так не находится — ищи его через query. Упоминание всей группы (%группа45) не учитывается")]
        int? mentionedCharacterId = null,
        [Description("plotFolderId последней вводной предыдущей страницы; только вместе с afterPlotElementId")]
        int? afterPlotFolderId = null,
        [Description("plotElementId последней вводной предыдущей страницы: вернуть те, что идут после неё. Без него — с начала списка")]
        int? afterPlotElementId = null)
    {
        authContext.EnsureProjectGranted(projectId);

        if (string.IsNullOrWhiteSpace(query) && mentionedCharacterId is null)
        {
            throw new McpException("Передай query, mentionedCharacterId или оба. Список всех сюжетов даёт search_plots.");
        }

        if (afterPlotFolderId is null != afterPlotElementId is null)
        {
            throw new McpException("afterPlotFolderId и afterPlotElementId передавай вместе: оба из последней вводной предыдущего ответа.");
        }

        var project = new ProjectIdentification(projectId);
        try
        {
            return await plotApiViewService.SearchPlotElements(
                project,
                query,
                mentionedCharacterId is { } character ? new CharacterIdentification(project, character) : null,
                afterPlotFolderId is { } folder && afterPlotElementId is { } element
                    ? new PlotElementIdentification(project, folder, element)
                    : null);
        }
        catch (ArgumentException exception) when (exception.ParamName == nameof(query))
        {
            throw new McpException(
                $"Слишком длинный запрос: можно не больше {IPlotApiViewService.MaxQueryWords} разных слов "
                + $"и {IPlotApiViewService.MaxQueryLength} символов. Оставь самые редкие слова.");
        }
        catch (JoinRpgEntityNotFoundException)
        {
            string[] reasons = [
                .. mentionedCharacterId is null
                    ? Array.Empty<string>()
                    : [$"в проекте {projectId} нет персонажа {mentionedCharacterId} — id бери из search_characters или list_characters"],
                .. afterPlotElementId is null
                    ? Array.Empty<string>()
                    : [$"вводной {afterPlotElementId} из сюжета {afterPlotFolderId} нет среди найденных — передавай оба id последней вводной из ответа с теми же "
                        + "условиями, а если так и было, начни с первой страницы, без них"]];
            throw new McpException($"Не найдено: {string.Join("; либо ", reasons)}.");
        }
    }

    // plotFolderIds — именно List<int>: почему не массив и не интерфейс — см. CharacterMcpTools.GetCharacters.
    [McpServerTool(Name = "get_plots", ReadOnly = true, Destructive = false, OpenWorld = false), Description(
        "Сюжеты целиком по id: краткое содержание, TODO и последние версии всех вводных. Id бери из search_plots, get_plots_for_target или search_plot_elements. " +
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
