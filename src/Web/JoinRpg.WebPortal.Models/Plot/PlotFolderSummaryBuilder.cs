using JoinRpg.Data.Interfaces.Plots;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.Markdown;
using JoinRpg.Web.Plots.Folders;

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
    // Столько текста заведомо влезает в три строки списка на обычном экране.
    private const int ShortTextLength = 200;
    private const int ShortTextLines = 3;

    /// <returns><c>null</c>, если показывать нечего или нельзя.</returns>
    public static PlotFolderSummaryViewModel? Build(PlotFolderListItemDto folder, PlotAccessArguments access, ILinkRenderer linkRenderer)
        => Build(folder.MasterSummary, access.CanViewFolder(folder.IsActive), linkRenderer);

    /// <inheritdoc cref="Build(PlotFolderListItemDto, PlotAccessArguments, ILinkRenderer)"/>
    public static PlotFolderSummaryViewModel? Build(PlotFolderDetailsDto folder, PlotAccessArguments access, ILinkRenderer linkRenderer)
        => Build(folder.MasterSummary, access.CanViewFolder(folder.IsActive), linkRenderer);

    private static PlotFolderSummaryViewModel? Build(MarkdownString? summary, bool canView, ILinkRenderer linkRenderer)
    {
        if (!canView || string.IsNullOrWhiteSpace(summary?.Value))
        {
            return null;
        }

        var html = summary.ToHtmlString(linkRenderer).Value;
        // От текста из одних запрещённых тегов после очистки ничего не остаётся.
        return string.IsNullOrWhiteSpace(html) ? null : new PlotFolderSummaryViewModel(html, IsLong(summary, html, linkRenderer));
    }

    private static bool IsLong(MarkdownString summary, string html, ILinkRenderer linkRenderer)
    {
        // Картинки и видео в тексте не видны, а места занимают много.
        if (html.Contains("<img", StringComparison.OrdinalIgnoreCase) || html.Contains("<iframe", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var text = summary.ToPlainTextWithoutHtmlEscape(linkRenderer);
        return text.Length > ShortTextLength
            || text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Length > ShortTextLines;
    }
}
