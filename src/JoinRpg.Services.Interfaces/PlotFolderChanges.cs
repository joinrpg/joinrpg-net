namespace JoinRpg.Services.Interfaces;

/// <summary>
/// Частичная правка сюжета: <c>null</c> — поле не менять.
/// </summary>
public record PlotFolderChanges
{
    /// <summary>Название без тегов. Пустым быть не может.</summary>
    public string? Title { get; init; }

    /// <summary>Полный новый список тегов, с ведущим <c>#</c> или без него. Пустой список убирает все теги.</summary>
    public IReadOnlyCollection<string>? Tags { get; init; }

    /// <summary>Краткое содержание (markdown). Пустая строка стирает прежнее.</summary>
    public string? Summary { get; init; }

    /// <summary>Мастерское TODO. Пустая строка стирает прежнее.</summary>
    public string? Todo { get; init; }

    /// <summary>Восстановить сюжет, если он удалён. Без этого правка удалённого сюжета — отказ.</summary>
    public bool RestoreDeleted { get; init; }

    /// <summary>Менять нечего: не передано ни одного поля, и восстановить сюжет не просили.</summary>
    public bool IsEmpty => Title is null && Tags is null && Summary is null && Todo is null && !RestoreDeleted;
}
