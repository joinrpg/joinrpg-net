using JoinRpg.Data.Interfaces.Plots;
using JoinRpg.DataModel;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.Helpers;

namespace JoinRpg.Data.Interfaces;

public interface IPlotRepository : IDisposable
{
    /// <summary>
    /// Все папки сюжета проекта, включая удалённые, — для списка сюжетов.
    /// </summary>
    /// <remarks>Папки приходят в порядке, заданном мастерами.</remarks>
    Task<IReadOnlyList<PlotFolderListItemDto>> GetPlots(ProjectIdentification projectId);

    /// <summary>
    /// Названия всех папок сюжета проекта, включая удалённые, — для выбора сюжета из списка.
    /// </summary>
    /// <remarks>Порядок не определён, его задаёт вызывающий.</remarks>
    Task<IReadOnlyList<PlotFolderHeaderDto>> GetPlotFolderHeaders(ProjectIdentification projectId);

    /// <summary>
    /// Папки сюжета со вводными для страниц просмотра и редактирования — одним запросом, в порядке
    /// <paramref name="plotFolderIds"/> и без повторов. Каких папок нет, те в результат не попадают.
    /// </summary>
    /// <exception cref="ArgumentException">Папки из разных проектов.</exception>
    /// <remarks>
    /// Вводные приходят упорядоченными, каждая — с последней версией текста и датами соседних версий.
    /// Тексты остальных версий не выбираются: страницам они не нужны, а у больших папок история
    /// правок составляет основной объём данных.
    ///
    /// Если нужен ещё и рендеринг markdown, рендерер собирает <c>JoinrpgMarkdownLinkRendererFactory</c>
    /// по текстам этой папки.
    /// </remarks>
    Task<IReadOnlyList<PlotFolderDetailsDto>> GetPlotFolderDetails(IReadOnlyCollection<PlotFolderIdentification> plotFolderIds);

    /// <summary>Одна папка сюжета со вводными: <c>null</c>, если её нет.</summary>
    Task<PlotFolderDetailsDto?> GetPlotFolderDetails(PlotFolderIdentification plotFolderId);

    /// <summary>
    /// Одна вводная для страниц её просмотра и редактирования: <c>null</c>, если её нет.
    /// </summary>
    /// <param name="elementId">Идентификатор вводной.</param>
    /// <param name="version">Версия для показа; <c>null</c> — последняя.</param>
    /// <exception cref="ArgumentOutOfRangeException">Такой версии у вводной нет.</exception>
    Task<PlotElementDetailsDto?> GetPlotElementDetails(PlotElementIdentification elementId, int? version = null);

    /// <summary>
    /// Последние версии нескольких вводных разом, в порядке <paramref name="elementIds"/> и без повторов.
    /// Каких вводных нет, те в результат не попадают.
    /// </summary>
    /// <exception cref="ArgumentException">Вводные из разных проектов.</exception>
    Task<IReadOnlyList<PlotElementDetailsDto>> GetPlotElementDetails(IReadOnlyCollection<PlotElementIdentification> elementIds);

    /// <summary>
    /// Конкретные версии вводных разом, в порядке <paramref name="versionIds"/> и без повторов.
    /// Каких версий нет, те в результат не попадают.
    /// </summary>
    /// <exception cref="ArgumentException">Вводные из разных проектов.</exception>
    Task<IReadOnlyList<PlotElementDetailsDto>> GetPlotElementDetails(IReadOnlyCollection<PlotVersionIdentification> versionIds);

    Task<IReadOnlyCollection<PlotElement>> GetDirectPlotsForCharacter(CharacterIdentification characterId);
    /// <summary>
    /// Все неудалённые папки сюжета проекта со вводными — для плоского списка сюжетов.
    /// </summary>
    /// <remarks>
    /// Удалённые папки (<c>IsActive == false</c>) не возвращаются вовсе; удалённые вводные внутри
    /// живой папки — возвращаются, их отфильтровывает уже вызывающий.
    ///
    /// Вводные внутри каждой папки приходят упорядоченными, как и в
    /// <see cref="GetPlotFolderDetails(IReadOnlyCollection{PlotFolderIdentification})"/>. Порядок самих папок вызывающий задаёт сам.
    /// </remarks>
    Task<IReadOnlyList<PlotFolderDetailsDto>> GetActivePlotFolders(ProjectIdentification projectId);

    /// <summary>
    /// Папки сюжета, включая удалённые, где хотя бы одна вводная адресована кому-то из указанных
    /// персонажей или групп.
    /// </summary>
    /// <remarks>Папки приходят в порядке, заданном мастерами.</remarks>
    Task<IReadOnlyList<PlotFolderListItemDto>> GetPlotsForTargets(ProjectIdentification projectId, TargetsInfo targets);

    /// <summary>
    /// Папки сюжета с указанным тегом, включая удалённые.
    /// </summary>
    /// <remarks>Папки приходят в порядке, заданном мастерами.</remarks>
    Task<IReadOnlyList<PlotFolderListItemDto>> GetPlotsByTag(ProjectIdentification projectId, string tagName);

    Task<IReadOnlyCollection<PlotTextDto>> GetPlotsBySpecification(PlotSpecification plotSpecification);

    /// <summary>
    /// Неудалённые вводные неудалённых сюжетов, последняя версия которых подходит под условия.
    /// </summary>
    /// <remarks>
    /// Вводные приходят в порядке, заданном мастерами: по сюжетам, внутри сюжета — по его вводным.
    /// Только идентификаторы: частое слово находит вводные на миллионы символов, а показывают одну страницу.
    /// </remarks>
    /// <param name="projectId">Проект.</param>
    /// <param name="words">Подстроки, каждая из которых есть в тексте или в TODO. Регистр не важен, <c>ё</c> уже заменено на <c>е</c>.</param>
    /// <param name="anyOfInText">Подстроки, хотя бы одна из которых есть в тексте; пусто — условия нет.</param>
    Task<IReadOnlyList<PlotElementIdentification>> FindActiveElements(
        ProjectIdentification projectId,
        IReadOnlyCollection<string> words,
        IReadOnlyCollection<string> anyOfInText);
}

/// <summary>
/// Какие вводные и какие версии выбирает <see cref="IPlotRepository.GetPlotsBySpecification"/>.
/// </summary>
/// <param name="ElementTypes">Типы вводных; пустой набор не вернёт ничего.</param>
public record PlotSpecification(TargetsInfo Targets, PlotVersionFilter VersionFilter, IReadOnlyCollection<PlotElementType> ElementTypes)
{
    /// <summary>Совместный конструктор для выборки одного типа вводных.</summary>
    public PlotSpecification(TargetsInfo Targets, PlotVersionFilter VersionFilter, PlotElementType ElementType)
        : this(Targets, VersionFilter, [ElementType]) { }
}

public enum PlotVersionFilter
{
    PublishedVersion,
    LatestVersion,
}

public class PlotTextDto : IOrderableEntity
{
    public required MarkdownDbValue Content { get; set; }
    public required string TodoField { get; set; }
    public required bool Latest { get; set; }

    /// <summary>Эта версия опубликована адресатам вводной. Публикация сюжета всей игры — другое, см. docs/plot-visibility.md.</summary>
    public required bool Published { get; set; }

    /// <summary>Адресатам опубликована хотя бы какая-то версия.</summary>
    public required bool HasPublished { get; set; }

    /// <summary>Номер версии, опубликованной адресатам; <c>null</c>, если не опубликована ни одна.</summary>
    public required int? PublishedVersion { get; set; }

    public required bool Completed { get; set; }

    public required bool IsActive { get; set; }

    public required PlotVersionIdentification Id { get; set; }

    public required TargetsInfo Target { get; set; }

    /// <summary>Тип вводной. RoleGrid рендерится не из текста, а по ссылке на сетку.</summary>
    public required PlotElementType ElementType { get; set; }

    /// <summary>Ссылка на сетку ролей; заполнена только при <see cref="ElementType"/> == RoleGrid.</summary>
    public required ProjectRolesListIdentification? RolesListId { get; set; }

    int IOrderableEntity.Id => Id.PlotElementId.PlotElementId;
}
