namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Готовые наборы кнопок для <see cref="JoinDialog.Buttons"/>.
/// </summary>
public static class DialogButtons
{
    /// <summary>«Да» и «Нет» по центру; «Нет» — кнопка отмены.</summary>
    public static readonly IReadOnlyCollection<DialogButton> YesNo =
    [
        new(ButtonPreset.Yes, DialogButtonAlignment.Centered),
        new(ButtonPreset.No, DialogButtonAlignment.Centered)
    ];

    /// <summary>«Да», «Нет» и «Отмена» по центру.</summary>
    public static readonly IReadOnlyCollection<DialogButton> YesNoCancel =
    [
        ..YesNo
            .Append(new DialogButton(ButtonPreset.Cancel, DialogButtonAlignment.Centered))
    ];

    /// <summary>Одна кнопка «Понятно» по центру — для сообщений.</summary>
    public static readonly IReadOnlyCollection<DialogButton> Understand =
    [
        new(ButtonPreset.Understand, DialogButtonAlignment.Centered)
    ];

    /// <summary>«Сохранить» и «Отменить» справа; «Отменить» — кнопка отмены.</summary>
    public static readonly IReadOnlyCollection<DialogButton> SaveCancel =
    [
        new(ButtonPreset.Save),
        new(ButtonPreset.Cancel)
    ];
}
