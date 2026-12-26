using JoinRpg.DomainTypes.Plots;
using JoinRpg.XGameApi.Contract;

namespace JoinRpg.WebPortal.Managers.Plots;

/// <summary>
/// Чтение сюжетов и вводных для MCP-инструментов (ADR035), а позже и для x-game-api.
/// Каждый метод сам проверяет права мастера — вызывающая сторона может доверять результату.
/// </summary>
/// <remarks>Удалённые сюжеты и вводные не отдаются нигде.</remarks>
public interface IPlotApiViewService
{
    /// <summary>Сколько сюжетов на странице <see cref="SearchPlots"/> и <c>GetPlotsForTarget</c>.</summary>
    const int PageSize = 20;

    /// <summary>Сколько символов краткого содержания отдаётся в списках сюжетов.</summary>
    const int ListSummaryLength = 300;

    /// <summary>Сюжеты проекта в порядке, заданном мастерами.</summary>
    /// <param name="projectId">Проект.</param>
    /// <param name="query">Слова, каждое из которых есть в названии, тегах или кратком содержании; пусто — все сюжеты.</param>
    /// <param name="status">Статус сюжета.</param>
    /// <param name="after">Последний сюжет предыдущей страницы; <c>null</c> — первая страница.</param>
    /// <exception cref="JoinRpgEntityNotFoundException">Сюжета <paramref name="after"/> нет в проекте.</exception>
    Task<PlotSearchResult> SearchPlots(
        ProjectIdentification projectId,
        string? query = null,
        PlotStatusFilterEnum status = PlotStatusFilterEnum.Any,
        PlotFolderIdentification? after = null);

    /// <summary>Сюжеты со вводными, адресованными персонажу или группам, в которые он входит.</summary>
    /// <param name="characterId">Персонаж.</param>
    /// <param name="after">Последний сюжет предыдущей страницы; <c>null</c> — первая страница.</param>
    /// <exception cref="JoinRpgEntityNotFoundException">
    /// Персонажа нет в проекте, либо <paramref name="after"/> к нему не привязан.
    /// </exception>
    Task<PlotsForTarget> GetPlotsForTarget(CharacterIdentification characterId, PlotFolderIdentification? after = null);

    /// <summary>
    /// Сюжеты со вводными, адресованными группе или её надгруппам, — те, что есть у каждого персонажа группы.
    /// </summary>
    /// <param name="characterGroupId">Группа.</param>
    /// <param name="after">Последний сюжет предыдущей страницы; <c>null</c> — первая страница.</param>
    /// <exception cref="JoinRpgEntityNotFoundException">
    /// Группы нет в проекте, либо <paramref name="after"/> к ней не привязан.
    /// </exception>
    Task<PlotsForTarget> GetPlotsForTarget(CharacterGroupIdentification characterGroupId, PlotFolderIdentification? after = null);

    /// <summary>
    /// Сюжеты по id, в порядке запроса. Кого в проекте нет, те в результат не попадают —
    /// сверить, что нашлось всё, должен вызывающий.
    /// </summary>
    Task<IReadOnlyCollection<PlotInfo>> GetPlots(ProjectIdentification projectId, IReadOnlyCollection<int> plotFolderIds);

    /// <summary>
    /// Указанные версии вводных, в порядке запроса, без повторов. Если вводной или версии нет,
    /// в результат она не попадает — сверить, что нашлось всё, должен вызывающий.
    /// </summary>
    Task<IReadOnlyCollection<PlotElementInfo>> GetPlotElements(ProjectIdentification projectId, IReadOnlyCollection<PlotElementRequest> elements);
}
