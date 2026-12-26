using JoinRpg.DomainTypes.ProjectMetadata;

namespace JoinRpg.DomainTypes.Plots;

/// <summary>
/// Права пользователя на сюжеты проекта: единственное место с правилами, кто видит мастерские материалы.
/// </summary>
/// <remarks>
/// Публикация вводной игрокам и публикация сюжета игры всем — разные вещи, см. docs/plot-visibility.md.
/// </remarks>
/// <param name="Permissions">Права пользователя в проекте; пусто у не-мастера.</param>
/// <param name="GamePlotPublishedToAll">
/// Мастера после игры опубликовали весь сюжет игры для всех (<c>ProjectInfo.PublishPlot</c>).
/// Не путать с публикацией вводной её адресатам (<c>PlotElement.Published</c>).
/// </param>
/// <param name="ProjectLifecycleStatus">Статус проекта: от него зависит, можно ли править.</param>
public record class PlotAccessArguments(Permission[] Permissions, bool GamePlotPublishedToAll, ProjectLifecycleStatus ProjectLifecycleStatus)
{
    public bool HasEditAccess => Permissions.Contains(Permission.None) && ProjectLifecycleStatus.AllowsChanges();

    public bool HasMasterAccess => Permissions.Contains(Permission.None);
    public bool HasPlotEditorAccess => Permissions.Contains(Permission.CanManagePlots) && ProjectLifecycleStatus.AllowsChanges();

    /// <summary>
    /// Видит ли пользователь сам сюжет и его мастерские данные: название, теги, краткое содержание (но не TODO).
    /// </summary>
    /// <remarks>
    /// Опубликованы ли в сюжете вводные, сюда намеренно не передаётся: публикация вводной игрокам
    /// на видимость мастерских материалов не влияет.
    /// </remarks>
    public bool CanViewFolder(bool isActive) => HasMasterAccess || (GamePlotPublishedToAll && isActive);

    /// <summary>
    /// Видит ли пользователь вводную на страницах сюжетов. Что видит игрок у своего персонажа, решает не это правило.
    /// </summary>
    /// <param name="isActive">Вводная не удалена.</param>
    /// <param name="isMasterOnly">Мастерский текст: игрокам не публикуется, но открывается вместе со всем сюжетом игры.</param>
    /// <param name="isLastVersionPublished">Последняя версия опубликована адресатам. Для обычных вводных: черновики не показываем и после игры.</param>
    public bool CanViewElement(bool isActive, bool isMasterOnly, bool isLastVersionPublished)
        => HasMasterAccess || (GamePlotPublishedToAll && isActive && (isMasterOnly || isLastVersionPublished));
}
