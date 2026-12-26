using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace JoinRpg.Web.Plots.Folders;

/// <summary>
/// Форма создания и правки сюжета. Режим задаёт <see cref="PlotFolderId"/>: <c>null</c> — создание.
/// </summary>
/// <remarks>
/// Название из одних тегов форма не отлавливает: теги разбирает и проверяет сервис, отказ приходит с сервера.
/// </remarks>
public class PlotFolderFormViewModel
{
    public required ProjectIdentification ProjectId { get; init; }

    /// <summary>Сюжет, который правим; <c>null</c> — создаём новый.</summary>
    public PlotFolderIdentification? PlotFolderId { get; init; }

    [JsonIgnore]
    public bool IsCreating => PlotFolderId is null;

    [Display(
        Name = "Название сюжета",
        Description = "Вы можете указать теги прямо в названии. Пример: «Интриги Гэндальфа #мордор #гондор #костромская_область»")]
    [Required(ErrorMessage = "Необходимо указать название сюжета")]
    public string PlotFolderTitleAndTags { get; set; } = "";

    /// <summary>Краткое содержание сюжета, markdown. Необязательное.</summary>
    [Display(
        Name = "Краткое содержание",
        Description = "О чём сюжет, кто участвует, чем может закончиться. Чтобы понять сюжет, не читая вводные. Видно только мастерам; всем откроется, если после игры опубликовать сюжет игры для всех. Полезно ИИ-помощникам мастеров для поиска.")]
    public string Summary { get; set; } = "";

    [Display(Name = "TODO", Description = "Что сделать по сюжету")]
    public string TodoField { get; set; } = "";

    /// <summary>Сюжет не удалён. Только для показа: сохранение удалённого сюжета его восстанавливает.</summary>
    public bool IsActive { get; init; } = true;
}
