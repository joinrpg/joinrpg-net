using System.ComponentModel;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.XGameApi.Contract;

namespace JoinRpg.Mcp;

/// <summary>Какую версию какой вводной вернуть из <c>get_plot_elements</c>.</summary>
public sealed class McpPlotElementRequest
{
    [Description("Id вводной")]
    public required PlotElementIdentification PlotElementId { get; init; }

    [Description("Номер версии; без него — последняя")]
    public int? Version { get; init; }
}

/// <summary>
/// Страница сюжетов в ответе <c>search_plots</c>. Смысл полей — в <see cref="PlotSearchResult"/>, здесь
/// отличаются только id (ADR036 §6).
/// </summary>
public sealed class McpPlotSearchResult
{
    public required int TotalCount { get; init; }

    public required bool HasMore { get; init; }

    public required McpPlotSearchItem[] Plots { get; init; }

    internal static McpPlotSearchResult From(ProjectIdentification projectId, PlotSearchResult result) => new()
    {
        TotalCount = result.TotalCount,
        HasMore = result.HasMore,
        Plots = [.. result.Plots.Select(plot => new McpPlotSearchItem
        {
            PlotFolderId = new PlotFolderIdentification(projectId, plot.PlotFolderId),
            Title = plot.Title,
            Summary = plot.Summary,
            SummaryTruncated = plot.SummaryTruncated,
            Tags = plot.Tags,
            Status = plot.Status,
            ElementsCount = plot.ElementsCount,
        })],
    };
}

/// <inheritdoc cref="PlotSearchItem"/>
public sealed class McpPlotSearchItem
{
    public required PlotFolderIdentification PlotFolderId { get; init; }

    public required string Title { get; init; }

    public required string? Summary { get; init; }

    public required bool SummaryTruncated { get; init; }

    public required string[] Tags { get; init; }

    public required PlotStatusEnum Status { get; init; }

    public required int ElementsCount { get; init; }
}

/// <summary>Страница сюжетов в ответе <c>get_plots_for_target</c>, см. <see cref="PlotsForTarget"/>.</summary>
public sealed class McpPlotsForTarget
{
    public required int TotalCount { get; init; }

    public required bool HasMore { get; init; }

    public required McpPlotForTarget[] Plots { get; init; }

    internal static McpPlotsForTarget From(ProjectIdentification projectId, PlotsForTarget result) => new()
    {
        TotalCount = result.TotalCount,
        HasMore = result.HasMore,
        Plots = [.. result.Plots.Select(plot => McpPlotForTarget.From(projectId, plot))],
    };
}

/// <inheritdoc cref="PlotForTarget"/>
public sealed class McpPlotForTarget
{
    public required PlotFolderIdentification PlotFolderId { get; init; }

    public required string Title { get; init; }

    public required string? Summary { get; init; }

    public required bool SummaryTruncated { get; init; }

    public required string[] Tags { get; init; }

    public required PlotStatusEnum Status { get; init; }

    public required int ElementsCount { get; init; }

    public required McpPlotElementForTarget[] TargetedElements { get; init; }

    internal static McpPlotForTarget From(ProjectIdentification projectId, PlotForTarget plot)
    {
        var folderId = new PlotFolderIdentification(projectId, plot.PlotFolderId);
        return new McpPlotForTarget
        {
            PlotFolderId = folderId,
            Title = plot.Title,
            Summary = plot.Summary,
            SummaryTruncated = plot.SummaryTruncated,
            Tags = plot.Tags,
            Status = plot.Status,
            ElementsCount = plot.ElementsCount,
            TargetedElements = [.. plot.TargetedElements.Select(element => new McpPlotElementForTarget
            {
                PlotElementId = new PlotElementIdentification(folderId, element.PlotElementId),
                Relation = element.Relation,
                LastVersion = element.LastVersion,
                PublishedVersion = element.PublishedVersion,
            })],
        };
    }
}

/// <inheritdoc cref="PlotElementForTarget"/>
public sealed class McpPlotElementForTarget
{
    public required PlotElementIdentification PlotElementId { get; init; }

    public required PlotTargetRelationEnum Relation { get; init; }

    public required int LastVersion { get; init; }

    public required int? PublishedVersion { get; init; }
}

/// <summary>Страница вводных в ответе <c>search_plot_elements</c>, см. <see cref="PlotElementSearchResult"/>.</summary>
public sealed class McpPlotElementSearchResult
{
    public required int TotalCount { get; init; }

    public required bool HasMore { get; init; }

    public required McpPlotElementSearchItem[] Elements { get; init; }

    internal static McpPlotElementSearchResult From(ProjectIdentification projectId, PlotElementSearchResult result) => new()
    {
        TotalCount = result.TotalCount,
        HasMore = result.HasMore,
        Elements = [.. result.Elements.Select(element => McpPlotElementSearchItem.From(projectId, element))],
    };
}

/// <inheritdoc cref="PlotElementSearchItem"/>
public sealed class McpPlotElementSearchItem
{
    public required PlotElementIdentification PlotElementId { get; init; }

    public required PlotFolderIdentification PlotFolderId { get; init; }

    public required string PlotTitle { get; init; }

    public required McpCharacterReference[] TargetCharacters { get; init; }

    public required McpGroupHeader[] TargetGroups { get; init; }

    public required bool IsMasterOnly { get; init; }

    public required int LastVersion { get; init; }

    public required int? PublishedVersion { get; init; }

    public required PlotFragmentPlaceEnum FragmentPlace { get; init; }

    public required string Fragment { get; init; }

    public required int TextLength { get; init; }

    internal static McpPlotElementSearchItem From(ProjectIdentification projectId, PlotElementSearchItem element)
    {
        var folderId = new PlotFolderIdentification(projectId, element.PlotFolderId);
        return new McpPlotElementSearchItem
        {
            PlotElementId = new PlotElementIdentification(folderId, element.PlotElementId),
            PlotFolderId = folderId,
            PlotTitle = element.PlotTitle,
            TargetCharacters = McpCharacterReference.FromAll(projectId, element.TargetCharacters),
            TargetGroups = McpGroupHeader.FromAll(projectId, element.TargetGroups),
            IsMasterOnly = element.IsMasterOnly,
            LastVersion = element.LastVersion,
            PublishedVersion = element.PublishedVersion,
            FragmentPlace = element.FragmentPlace,
            Fragment = element.Fragment,
            TextLength = element.TextLength,
        };
    }
}
