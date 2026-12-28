using JoinRpg.DomainTypes.Plots;

namespace JoinRpg.Services.Interfaces;

public interface IPlotService
{
    /// <param name="projectId">Проект, в котором создаётся сюжет.</param>
    /// <param name="masterTitle">Название сюжета вместе с тегами.</param>
    /// <param name="todo">Мастерское TODO.</param>
    /// <param name="summary">Краткое содержание сюжета (markdown); <c>null</c> и пробелы — пусто.</param>
    Task<PlotFolderIdentification> CreatePlotFolder(ProjectIdentification projectId, string masterTitle, string todo, string? summary);

    /// <summary>
    /// Меняет только переданные поля сюжета. Если ничего не изменилось, дата правки остаётся прежней.
    /// </summary>
    /// <exception cref="JoinRpgEntityNotFoundException">
    /// Сюжета нет в проекте, или он удалён, а <see cref="PlotFolderChanges.RestoreDeleted"/> не задан.
    /// </exception>
    /// <exception cref="FieldRequiredException">Название пустое.</exception>
    /// <exception cref="JoinValidationException">Не передано ни одного поля, или какой-то из тегов недопустим.</exception>
    Task UpdatePlotFolder(PlotFolderIdentification plotFolderId, PlotFolderChanges changes);

    Task<PlotVersionIdentification> CreatePlotElement(PlotFolderIdentification plotFolderId, string content, string todoField,
      IReadOnlyCollection<CharacterGroupIdentification> targetGroups, IReadOnlyCollection<CharacterIdentification> targetChars, PlotElementType elementType, bool isMasterOnly,
      ProjectRolesListIdentification? projectRolesListId = null);

    Task DeleteFolder(int projectId, int plotFolderId);
    Task DeleteElement(PlotElementIdentification plotElementId);

    /// <summary>
    /// Правит вводную целиком. Неопубликованную может править любой мастер, опубликованную — только редактор сюжетов
    /// (остальным остаётся <see cref="EditPlotElementText"/>).
    /// </summary>
    Task EditPlotElement(PlotElementIdentification plotelementid, string contents, string todoField,
      IReadOnlyCollection<CharacterGroupIdentification> targetGroups, IReadOnlyCollection<CharacterIdentification> targetChars, bool isMasterOnly,
      ProjectRolesListIdentification? projectRolesListId = null);

    Task PublishElementVersion(PlotVersionIdentification version, bool sendNotification, string? commentText);

    Task UnPublishElement(PlotElementIdentification element);

    /// <summary>
    /// Правит только текст и TODO. Доступно любому мастеру: игроки увидят новую версию лишь после публикации.
    /// Удалённая вводная восстанавливается; если она была опубликована, это может только редактор сюжетов.
    /// </summary>
    Task EditPlotElementText(PlotElementIdentification plotelementid, string content, string todoField);
    Task<IReadOnlyList<PlotFolderIdentification>> ReorderPlots(PlotFolderIdentification plotFolderId, PlotFolderIdentification? afterPlotFolderId);
    Task<IReadOnlyList<PlotElementIdentification>> ReorderPlotByChar(CharacterIdentification characterIdentification, PlotElementIdentification targetId, PlotElementIdentification? afterId);
    Task<IReadOnlyList<PlotElementIdentification>> ReorderPlotElements(PlotElementIdentification plotElementId, PlotElementIdentification? afterPlotElementId);
}
