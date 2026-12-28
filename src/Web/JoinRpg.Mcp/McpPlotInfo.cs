using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.XGameApi.Contract;

namespace JoinRpg.Mcp;

/// <summary>
/// Сюжет в ответе <c>get_plots</c>.
/// </summary>
/// <remarks>
/// Отдельный тип, а не <see cref="PlotInfo"/>: ответ ограничен по объёму (ADR035 §4), и часть вводных
/// приходит без текста или одним id.
/// </remarks>
public sealed class McpPlotInfo
{
    public required PlotFolderIdentification PlotFolderId { get; init; }

    public required string Title { get; init; }

    public required string? Summary { get; init; }

    public required string? Todo { get; init; }

    public required string[] Tags { get; init; }

    public required PlotStatusEnum Status { get; init; }

    public required McpPlotMentions? Mentions { get; init; }

    public required McpPlotElementInfo[] Elements { get; init; }

    /// <summary>Вводные, которые не поместились в ответ: их запрашивают через <c>get_plot_elements</c>.</summary>
    public required PlotElementIdentification[]? MoreElementIds { get; init; }

    /// <summary>
    /// Шапки сюжетов отдаются всегда и целиком, остаток бюджета достаётся вводным по порядку.
    /// </summary>
    internal static McpPlotInfo[] FromAll(ProjectIdentification projectId, IReadOnlyCollection<PlotInfo> plots)
    {
        var budget = new McpTextBudget();
        foreach (var plot in plots)
        {
            budget.Spend(plot.Summary, plot.Todo);
        }

        var elementsLeft = PlotMcpTools.MaxElementsInPlots;
        List<McpPlotInfo> result = [];

        foreach (var plot in plots)
        {
            var shown = plot.Elements.Take(elementsLeft).ToArray();
            elementsLeft -= shown.Length;
            PlotElementIdentification[] more =
                [.. plot.Elements.Skip(shown.Length).Select(element => McpPlotElementInfo.GetId(projectId, element))];

            result.Add(new McpPlotInfo
            {
                PlotFolderId = new PlotFolderIdentification(projectId, plot.PlotFolderId),
                Title = plot.Title,
                Summary = plot.Summary,
                Todo = plot.Todo,
                Tags = plot.Tags,
                Status = plot.Status,
                Mentions = McpPlotMentions.From(projectId, plot.Mentions),
                Elements = [.. shown.Select(element => McpPlotElementInfo.InsidePlot(projectId, element, budget))],
                MoreElementIds = more.Length == 0 ? null : more,
            });
        }

        return [.. result];
    }
}

/// <summary>
/// Сохранённый сюжет в ответе <c>update_plot</c> — без вводных: инструмент их не меняет, а места они заняли бы много.
/// </summary>
public sealed class McpUpdatedPlot
{
    public required PlotFolderIdentification PlotFolderId { get; init; }

    public required string Title { get; init; }

    public required string[] Tags { get; init; }

    /// <summary>Вместе с пометкой сервера.</summary>
    public required string? Summary { get; init; }

    public required string? Todo { get; init; }

    public required PlotStatusEnum Status { get; init; }

    /// <summary>Абсолютная ссылка на сюжет: после правки мастеру естественно его открыть.</summary>
    public required string PlotUrl { get; init; }

    internal static McpUpdatedPlot From(
        ProjectIdentification projectId, PlotInfo plot, IUriLocator<PlotFolderIdentification> plotLocator)
    {
        var plotFolderId = new PlotFolderIdentification(projectId, plot.PlotFolderId);
        return new()
        {
            PlotFolderId = plotFolderId,
            Title = plot.Title,
            Tags = plot.Tags,
            Summary = plot.Summary,
            Todo = plot.Todo,
            Status = plot.Status,
            PlotUrl = plotLocator.GetUri(plotFolderId).AbsoluteUri,
        };
    }
}

/// <summary>
/// Вводная в ответах <c>get_plots</c> и <c>get_plot_elements</c>.
/// </summary>
public sealed class McpPlotElementInfo
{
    public required PlotElementIdentification PlotElementId { get; init; }

    /// <summary>Не заполнено в <c>get_plots</c>: там вводная уже лежит внутри сюжета.</summary>
    public required PlotFolderIdentification? PlotFolderId { get; init; }

    /// <inheritdoc cref="PlotFolderId"/>
    public required string? PlotTitle { get; init; }

    public required PlotElementTypeEnum ElementType { get; init; }

    public required McpCharacterReference[] TargetCharacters { get; init; }

    public required McpGroupHeader[] TargetGroups { get; init; }

    public required bool IsMasterOnly { get; init; }

    public required bool IsCompleted { get; init; }

    public required int LastVersion { get; init; }

    public required int? PublishedVersion { get; init; }

    public required int Version { get; init; }

    public required string? Text { get; init; }

    /// <summary><c>true</c>, если текст есть, но не поместился в ответ.</summary>
    public required bool? TextOmitted { get; init; }

    /// <summary>Длина непоместившегося текста.</summary>
    public required int? TextLength { get; init; }

    public required string? Todo { get; init; }

    public required DateTime ModifiedAt { get; init; }

    public required McpPlotVersionAuthor? ModifiedBy { get; init; }

    public required McpPlotMentions? Mentions { get; init; }

    public required ProjectRolesListIdentification? RoleGridId { get; init; }

    public required string? RoleGridName { get; init; }

    internal static PlotElementIdentification GetId(ProjectIdentification projectId, PlotElementInfo element)
        => new(new PlotFolderIdentification(projectId, element.PlotFolderId), element.PlotElementId);

    /// <summary>
    /// Первая вводная отдаётся целиком, даже если она длиннее бюджета: иначе длинный текст нельзя
    /// было бы прочитать совсем.
    /// </summary>
    internal static McpPlotElementInfo[] FromAll(ProjectIdentification projectId, IReadOnlyCollection<PlotElementInfo> elements)
    {
        var budget = new McpTextBudget();
        return [.. elements.Select((element, index) => From(projectId, element, budget, force: index == 0, insidePlot: false))];
    }

    internal static McpPlotElementInfo InsidePlot(ProjectIdentification projectId, PlotElementInfo element, McpTextBudget budget)
        => From(projectId, element, budget, force: false, insidePlot: true);

    private static McpPlotElementInfo From(
        ProjectIdentification projectId, PlotElementInfo element, McpTextBudget budget, bool force, bool insidePlot)
    {
        budget.Spend(element.Todo);

        var omitted = element.Text is not null && !budget.TrySpend(element.Text, force);
        var id = GetId(projectId, element);

        return new McpPlotElementInfo
        {
            PlotElementId = id,
            PlotFolderId = insidePlot ? null : id.PlotFolderId,
            PlotTitle = insidePlot ? null : element.PlotTitle,
            ElementType = element.ElementType,
            TargetCharacters = McpCharacterReference.FromAll(projectId, element.TargetCharacters),
            TargetGroups = McpGroupHeader.FromAll(projectId, element.TargetGroups),
            IsMasterOnly = element.IsMasterOnly,
            IsCompleted = element.IsCompleted,
            LastVersion = element.LastVersion,
            PublishedVersion = element.PublishedVersion,
            Version = element.Version,
            Text = omitted ? null : element.Text,
            TextOmitted = omitted ? true : null,
            TextLength = omitted ? element.Text!.Length : null,
            Todo = element.Todo,
            ModifiedAt = element.ModifiedAt,
            ModifiedBy = element.ModifiedBy is { } author
                ? new McpPlotVersionAuthor { UserId = new UserIdentification(author.UserId), DisplayName = author.DisplayName }
                : null,
            Mentions = McpPlotMentions.From(projectId, element.Mentions),
            RoleGridId = ProjectRolesListIdentification.FromOptional(projectId, element.RoleGridId),
            RoleGridName = element.RoleGridName,
        };
    }
}

/// <summary>Кто сохранил версию вводной.</summary>
public sealed class McpPlotVersionAuthor
{
    public required UserIdentification UserId { get; init; }

    public required string DisplayName { get; init; }
}

/// <summary>Персонажи и группы, упомянутые в тексте.</summary>
public sealed class McpPlotMentions
{
    public required McpCharacterReference[] Characters { get; init; }

    public required McpGroupHeader[] Groups { get; init; }

    internal static McpPlotMentions? From(ProjectIdentification projectId, PlotMentions? mentions) => mentions is null
        ? null
        : new McpPlotMentions
        {
            Characters = McpCharacterReference.FromAll(projectId, mentions.Characters),
            Groups = McpGroupHeader.FromAll(projectId, mentions.Groups),
        };
}
