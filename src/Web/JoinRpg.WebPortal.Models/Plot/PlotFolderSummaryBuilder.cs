using JoinRpg.Data.Interfaces.Plots;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.Markdown;

namespace JoinRpg.Web.Models.Plot;

/// <summary>
/// Краткое содержание сюжета для показа.
/// </summary>
/// <remarks>
/// Это мастерский материал: его видят те же, кто видит сюжет (<see cref="PlotAccessArguments.CanViewFolder"/>).
/// Опубликованы ли вводные игрокам, значения не имеет — см. docs/plot-visibility.md.
/// </remarks>
internal static class PlotFolderSummaryBuilder
{
    /// <returns>Готовый HTML; <c>null</c>, если показывать нечего или нельзя.</returns>
    public static string? Build(PlotFolderListItemDto folder, PlotAccessArguments access, ILinkRenderer linkRenderer)
        => Build(folder.MasterSummary, access.CanViewFolder(folder.IsActive), linkRenderer);

    /// <inheritdoc cref="Build(PlotFolderListItemDto, PlotAccessArguments, ILinkRenderer)"/>
    public static string? Build(PlotFolderDetailsDto folder, PlotAccessArguments access, ILinkRenderer linkRenderer)
        => Build(folder.MasterSummary, access.CanViewFolder(folder.IsActive), linkRenderer);

    private static string? Build(MarkdownString? summary, bool canView, ILinkRenderer linkRenderer)
    {
        if (!canView || string.IsNullOrWhiteSpace(summary?.Value))
        {
            return null;
        }

        var html = summary.ToHtmlString(linkRenderer).Value;
        // От текста из одних запрещённых тегов после очистки ничего не остаётся.
        return string.IsNullOrWhiteSpace(html) ? null : html;
    }
}
