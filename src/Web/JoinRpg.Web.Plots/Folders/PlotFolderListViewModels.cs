namespace JoinRpg.Web.Plots.Folders;

/// <param name="PlotFolderId">Идентификатор сюжета.</param>
/// <param name="Name">Название сюжета.</param>
/// <param name="ElementsCount">Сколько вводных видит пользователь.</param>
/// <param name="TodoField">Мастерское TODO; у не-мастера пустое.</param>
/// <param name="SummaryHtml">Краткое содержание, готовый HTML: markdown рендерит и очищает сервер. <c>null</c>, если не заполнено или пользователю его видеть нельзя.</param>
/// <param name="TagNames">Теги сюжета.</param>
/// <param name="Status">Статус сюжета.</param>
/// <param name="PlotAccessArguments">Права пользователя на сюжеты проекта.</param>
public record class PlotFolderListItemViewModel(
    PlotFolderIdentification PlotFolderId,
    string Name,
    int ElementsCount,
    string TodoField,
    string? SummaryHtml,
    IReadOnlyCollection<string> TagNames,
    PlotStatus Status,
    PlotAccessArguments PlotAccessArguments
    ) : IPlotFolderListItemViewModel, IPlotFolderLink, IMoveableListItem
{
    public bool HasEditAccess => PlotAccessArguments.HasEditAccess;

    /// <summary>Перестановка сюжетов в списке без перезагрузки (#238): родитель — проект.</summary>
    string IMoveableListItem.Id => PlotFolderId.ToString();

    string IMoveableListItem.ParentId => PlotFolderId.ProjectId.ToString();

    string IMoveableListItem.DisplayText => Name;

    string IMoveableListItem.Subtext => TodoField;
}

public record class PlotFolderListViewModel(
    ProjectIdentification ProjectId,
    IReadOnlyCollection<PlotFolderListItemViewModel> Folders,
    PlotAccessArguments PlotAccessArguments,
    string Title
    ) : IPlotFolderListViewModel
{
    /// <summary>Фильтр из адреса страницы, с которым список открывается.</summary>
    public PlotListFilterView InitialFilter { get; init; }

    public bool HasMasterAccess => PlotAccessArguments.HasMasterAccess;

    public bool HasEditAccess => PlotAccessArguments.HasEditAccess;

    public bool HasPlotEditorAccess => PlotAccessArguments.HasPlotEditorAccess;
}
