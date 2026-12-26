using JoinRpg.DomainTypes.Plots;

namespace JoinRpg.Data.Interfaces.Plots;

/// <summary>
/// Папка сюжета в том виде, в котором её показывают списки сюжетов: без самих вводных,
/// только их количество.
/// </summary>
/// <param name="Id">Идентификатор папки.</param>
/// <param name="MasterTitle">Мастерское название сюжета.</param>
/// <param name="TodoField">Мастерское TODO по папке. Только для мастеров.</param>
/// <param name="IsActive">Папка не удалена.</param>
/// <param name="Tags">Теги сюжета, упорядоченные по алфавиту.</param>
/// <param name="ActiveElementsCount">Сколько в папке неудалённых вводных.</param>
/// <param name="PublishedElementsCount">Сколько неудалённых вводных опубликовано (любой версией).</param>
/// <param name="HasIncompleteElements">Есть неудалённые вводные, которые мастера ещё не отметили доделанными.</param>
public record PlotFolderListItemDto(
    PlotFolderIdentification Id,
    string MasterTitle,
    string TodoField,
    bool IsActive,
    IReadOnlyList<string> Tags,
    int ActiveElementsCount,
    int PublishedElementsCount,
    bool HasIncompleteElements)
{
    /// <summary>По папке нечего доделывать: нет TODO и все живые вводные завершены.</summary>
    /// <remarks>То же правило, что в <see cref="PlotFolderDetailsDto.Completed"/>: нужна хотя бы одна живая вводная.</remarks>
    public bool Completed
        => IsActive
        && string.IsNullOrWhiteSpace(TodoField)
        && !HasIncompleteElements
        && ActiveElementsCount > 0;

    /// <summary>Папка в работе.</summary>
    public bool InWork => IsActive && !Completed;
}

/// <summary>
/// Папка сюжета для выбора из списка: только идентификатор и название.
/// </summary>
/// <param name="Id">Идентификатор папки.</param>
/// <param name="MasterTitle">Мастерское название сюжета.</param>
public record PlotFolderHeaderDto(PlotFolderIdentification Id, string MasterTitle);
