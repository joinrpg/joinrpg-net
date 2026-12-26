using JoinRpg.Common.PrimitiveTypes.Users;
using JoinRpg.DomainTypes.Plots;

namespace JoinRpg.Data.Interfaces.Plots;

/// <summary>
/// Вводная в том виде, в котором её показывает страница сюжета: одна конкретная версия
/// плюс метаданные соседних, чтобы нарисовать переходы «предыдущая/следующая».
/// </summary>
/// <remarks>
/// Тексты остальных версий сюда намеренно не входят: страницам нужен контент только
/// отображаемой версии, а у крупных папок история правок — основной объём данных.
/// </remarks>
/// <param name="Id">Идентификатор вводной.</param>
/// <param name="ElementType">Тип вводной (обычная, входящая в группу и т.п.).</param>
/// <param name="IsMasterOnly">Мастерский текст: игрокам не показывается, но виден всем, если опубликован сюжет всей игры.</param>
/// <param name="IsActive">Вводная не удалена.</param>
/// <param name="IsCompleted">Мастера отметили вводную как доделанную. Отдельный флаг в БД,
/// не то же самое, что «опубликована последняя версия»: от него зависит статус всей папки.</param>
/// <param name="PublishedVersion">Номер версии, опубликованной адресатам вводной, <c>null</c> если не опубликована ни одна.</param>
/// <param name="Target">Персонажи и группы, которым адресована вводная.</param>
/// <param name="PlotFolderMasterTitle">Название папки сюжета — страницы показывают его в заголовке.</param>
/// <param name="PlotFolderIsActive">
/// Папка не удалена. Из <paramref name="IsActive"/> это не следует: вводную удалённой папки можно восстановить отдельно.
/// </param>
/// <param name="CurrentVersion">Отображаемая версия.</param>
/// <param name="LastVersionNumber">
/// Номер последней версии вводной. Нужен отдельно от <paramref name="CurrentVersion"/>:
/// статус вводной считается по последней версии, а показывать можно любую.
/// </param>
/// <param name="LastVersionTodoField">
/// Мастерское TODO последней версии. Отдельно от <paramref name="CurrentVersion"/>, потому что
/// страница редактирования вводной показывает текст запрошенной версии, но TODO — всегда последней.
/// </param>
/// <param name="PrevVersionModifiedAt">Дата правки предыдущей версии, <c>null</c> если отображается первая.</param>
/// <param name="NextVersionModifiedAt">Дата правки следующей версии, <c>null</c> если отображается последняя.</param>
/// <param name="RolesListId">
/// Ссылка на сохранённую сетку ролей, <c>null</c> для всех типов, кроме <c>RoleGrid</c>.
/// Сетка могла быть удалена — ссылка мягкая (ADR029), доступность проверяет потребитель.
/// </param>
public record PlotElementDetailsDto(
    PlotElementIdentification Id,
    PlotElementType ElementType,
    bool IsMasterOnly,
    bool IsActive,
    bool IsCompleted,
    int? PublishedVersion,
    TargetsInfo Target,
    string PlotFolderMasterTitle,
    bool PlotFolderIsActive,
    PlotElementVersionDto CurrentVersion,
    int LastVersionNumber,
    string LastVersionTodoField,
    DateTime? PrevVersionModifiedAt,
    DateTime? NextVersionModifiedAt,
    ProjectRolesListIdentification? RolesListId)
{
    /// <summary>Отображаемая версия — та же, что опубликована.</summary>
    public bool IsCurrentVersionPublished => PublishedVersion == CurrentVersion.Version;

    /// <summary>Опубликована последняя версия — по вводной нечего доделывать.</summary>
    public bool IsLastVersionPublished => PublishedVersion == LastVersionNumber;
}

/// <summary>
/// Одна версия текста вводной.
/// </summary>
/// <param name="Version">Номер версии.</param>
/// <param name="Content">Текст вводной (markdown).</param>
/// <param name="TodoField">Мастерское TODO по этой версии.</param>
/// <param name="ModifiedAt">Когда версия была сохранена.</param>
/// <param name="Author">Кто сохранил версию, <c>null</c> для старых записей без автора.</param>
public record PlotElementVersionDto(
    int Version,
    MarkdownString? Content,
    string TodoField,
    DateTime ModifiedAt,
    UserInfoHeader? Author);

/// <summary>
/// Папка сюжета в том виде, в котором её показывают страницы редактирования и удаления.
/// </summary>
/// <param name="Id">Идентификатор папки.</param>
/// <param name="MasterTitle">Мастерское название сюжета.</param>
/// <param name="TodoField">Мастерское TODO по папке.</param>
/// <param name="MasterSummary">Краткое содержание сюжета (markdown), <c>null</c>, если не заполнено. Мастерский материал: кому показывать, решает <see cref="PlotAccessArguments.CanViewFolder"/>.</param>
/// <param name="IsActive">Папка не удалена.</param>
/// <param name="Tags">Теги сюжета, упорядоченные по алфавиту.</param>
/// <param name="Elements">Вводные папки в порядке, заданном мастерами.</param>
public record PlotFolderDetailsDto(
    PlotFolderIdentification Id,
    string MasterTitle,
    string TodoField,
    MarkdownString? MasterSummary,
    bool IsActive,
    IReadOnlyList<string> Tags,
    IReadOnlyList<PlotElementDetailsDto> Elements)
{
    /// <summary>По папке нечего доделывать: нет TODO и все живые вводные завершены.</summary>
    /// <remarks>Нужна хотя бы одна живая вводная. То же правило — в <see cref="PlotFolderListItemDto.Completed"/>.</remarks>
    public bool Completed
        => IsActive
        && string.IsNullOrWhiteSpace(TodoField)
        && Elements.All(e => e.IsCompleted || !e.IsActive)
        && Elements.Any(e => e.IsActive);

    /// <summary>Папка в работе.</summary>
    public bool InWork => IsActive && !Completed;
}
