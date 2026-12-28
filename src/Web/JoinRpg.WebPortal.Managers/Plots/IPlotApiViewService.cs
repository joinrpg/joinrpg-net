using JoinRpg.DomainTypes.Plots;
using JoinRpg.Services.Interfaces;
using JoinRpg.XGameApi.Contract;

namespace JoinRpg.WebPortal.Managers.Plots;

/// <summary>
/// Чтение сюжетов и вводных (ADR035) и правка шапки сюжета для MCP-инструментов и x-game-api.
/// Каждый метод сам проверяет права мастера — вызывающая сторона может доверять результату.
/// </summary>
/// <remarks>Удалённые сюжеты и вводные не отдаются нигде.</remarks>
public interface IPlotApiViewService
{
    /// <summary>Сколько сюжетов или вводных на странице у всех методов с листанием.</summary>
    const int PageSize = 20;

    /// <summary>Сколько символов краткого содержания отдаётся в списках сюжетов.</summary>
    const int ListSummaryLength = 300;

    /// <summary>Сколько разных слов принимает поиск по текстам вводных.</summary>
    const int MaxQueryWords = 10;

    /// <summary>Сколько символов запроса принимает поиск по текстам вводных.</summary>
    const int MaxQueryLength = 200;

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
    /// Поиск по последним версиям вводных, в том числе мастерских. Заданные условия сужают друг друга;
    /// нужно хотя бы одно.
    /// </summary>
    /// <param name="projectId">Проект.</param>
    /// <param name="query">Слова, каждое из которых есть в тексте или TODO вводной.</param>
    /// <param name="mentionedCharacterId">Персонаж, упомянутый в тексте директивой.</param>
    /// <param name="after">Последняя вводная предыдущей страницы; <c>null</c> — первая страница.</param>
    /// <exception cref="ArgumentException">
    /// Не задано ни одного условия, либо запрос больше <see cref="MaxQueryWords"/> слов или <see cref="MaxQueryLength"/> символов.
    /// </exception>
    /// <exception cref="JoinRpgEntityNotFoundException">
    /// Персонажа нет в проекте, либо вводная <paramref name="after"/> под условия не подходит.
    /// </exception>
    Task<PlotElementSearchResult> SearchPlotElements(
        ProjectIdentification projectId,
        string? query = null,
        CharacterIdentification? mentionedCharacterId = null,
        PlotElementIdentification? after = null);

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

    /// <summary>
    /// Меняет переданные поля сюжета, остальные не трогает. Нужно право редактировать сюжеты и активный проект.
    /// Отказы — те же, что у <see cref="IPlotService.UpdatePlotFolder"/>, и ещё название с #тегом.
    /// </summary>
    /// <param name="plotFolderId">Сюжет.</param>
    /// <param name="changes">Что изменить.</param>
    /// <param name="source">
    /// Откуда правка. Для <see cref="PlotEditSource.Mcp"/> изменённое краткое содержание получает первой строкой
    /// <see cref="PlotSummaryMark.Text"/>.
    /// </param>
    /// <returns>
    /// Сохранённый сюжет, как его отдаёт <see cref="GetPlots"/>; <c>null</c> — правка записана, но сюжет сразу после этого удалили.
    /// </returns>
    /// <exception cref="JoinRpgEntityNotFoundException">Сюжета нет в проекте, или он удалён.</exception>
    /// <exception cref="FieldRequiredException">Название пустое.</exception>
    /// <exception cref="JoinValidationException">Остальные неверные данные; текст исключения можно показать пользователю.</exception>
    Task<PlotInfo?> UpdatePlot(PlotFolderIdentification plotFolderId, PlotFolderChanges changes, PlotEditSource source);
}
