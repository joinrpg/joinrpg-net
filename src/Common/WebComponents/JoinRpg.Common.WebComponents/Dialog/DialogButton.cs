namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Описание кнопки футера <see cref="JoinDialog"/> (параметр <see cref="JoinDialog.Buttons"/>).
/// Нажатие закрывает окно, а <see cref="Name"/> становится результатом <see cref="JoinDialog.ShowModalAsync"/>.
/// </summary>
public class DialogButton
{
    /// <summary>
    /// Стандартный пресет кнопки: подпись и иконка по умолчанию.
    /// </summary>
    /// <seealso cref="ButtonPreset"/>
    public ButtonPreset Preset { get; set; }

    /// <summary>
    /// <c>true</c> — кнопка неактивна.
    /// </summary>
    public bool Disabled { get; set; }

    /// <summary>
    /// <c>true</c> — это кнопка отмены: её имя возвращается, когда окно закрыли без кнопки (крестик, Esc),
    /// <see cref="JoinDialog.DisableSubmit"/> её не отключает, а без интерактивности она закрывает окно сама.
    /// </summary>
    public bool Cancel { get; set; }

    /// <summary>
    /// Выравнивание кнопки в футере. По умолчанию — справа.
    /// </summary>
    public DialogButtonAlignment Alignment { get; set; }

    /// <summary>
    /// Имя кнопки — по нему вызывающий код узнаёт, какую кнопку нажали. У кнопки с пресетом
    /// (<see cref="Preset"/> не <see cref="ButtonPreset.None"/>) имя — название пресета.
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// Подпись кнопки. Передаётся в <see cref="JoinButton.Label"/>.
    /// </summary>
    public string? Label { get; set; }

    /// <summary>
    /// Иконка кнопки. Передаётся в <see cref="JoinButton.Icon"/>.
    /// </summary>
    public JoinIconType? Icon { get; set; }

    /// <summary>
    /// Цветовой вариант кнопки. Передаётся в <see cref="JoinButton.Variation"/>.
    /// </summary>
    /// <seealso cref="VariationStyleEnum"/>
    public VariationStyleEnum? Variation { get; set; }

    /// <summary>
    /// Проверка перед закрытием окна: <c>false</c> — окно остаётся открытым, а фокус переходит на первое
    /// невалидное поле. Так <see cref="JoinFormDialog{TViewModel}"/> не отправляет невалидную форму.
    /// </summary>
    internal Func<bool>? CanClose { get; init; }

    /// <summary>
    /// Создаёт кнопку со своими именем и подписью.
    /// </summary>
    /// <param name="name">Имя кнопки (<see cref="Name"/>), непустое.</param>
    /// <param name="label">Подпись кнопки (<see cref="Label"/>), непустая.</param>
    /// <param name="icon">Иконка кнопки (<see cref="Icon"/>).</param>
    /// <param name="variation">Цветовой вариант (<see cref="Variation"/>).</param>
    /// <param name="alignment">Выравнивание в футере (<see cref="Alignment"/>).</param>
    /// <param name="disabled">Кнопка неактивна (<see cref="Disabled"/>).</param>
    /// <param name="cancel">Кнопка отмены (<see cref="Cancel"/>).</param>
    /// <exception cref="ArgumentNullException">Не задано имя или подпись.</exception>
    /// <exception cref="ArgumentException">Имя или подпись — пустая строка.</exception>
    public DialogButton(
        string name,
        string label,
        JoinIconType? icon = null,
        VariationStyleEnum? variation = null,
        DialogButtonAlignment alignment = DialogButtonAlignment.Right,
        bool disabled = false,
        bool cancel = false)
    {
        Name = (name ?? throw new ArgumentNullException(nameof(name), "Button name must not be null")).Trim();
        if (string.IsNullOrEmpty(Name))
        {
            throw new ArgumentException("Button name must not be empty string", nameof(name));
        }

        Label = (label ?? throw new ArgumentNullException(nameof(label), "Button label must not be null")).Trim();
        if (string.IsNullOrEmpty(Label))
        {
            throw new ArgumentException("Button label must not be empty string", nameof(label));
        }

        Icon = icon;
        Variation = variation;
        Alignment = alignment;
        Disabled = disabled;
        Cancel = cancel;
    }

    /// <summary>
    /// Создаёт кнопку по пресету: имя — название пресета, подпись и иконка — из пресета, если не заданы.
    /// </summary>
    /// <param name="preset">Пресет кнопки (<see cref="Preset"/>), не <see cref="ButtonPreset.None"/>.</param>
    /// <param name="alignment">Выравнивание в футере (<see cref="Alignment"/>).</param>
    /// <param name="disabled">Кнопка неактивна (<see cref="Disabled"/>).</param>
    /// <param name="label">Своя подпись вместо подписи пресета (<see cref="Label"/>).</param>
    /// <param name="icon">Своя иконка вместо иконки пресета (<see cref="Icon"/>).</param>
    /// <param name="variation">Цветовой вариант (<see cref="Variation"/>).</param>
    /// <param name="cancel">Кнопка отмены (<see cref="Cancel"/>).</param>
    /// <exception cref="ArgumentException">Передан <see cref="ButtonPreset.None"/> — для своей кнопки другой конструктор.</exception>
    public DialogButton(
        ButtonPreset preset,
        DialogButtonAlignment alignment = DialogButtonAlignment.Right,
        bool disabled = false,
        string? label = null,
        JoinIconType? icon = null,
        VariationStyleEnum? variation = null,
        bool cancel = false)
    {
        if (preset == ButtonPreset.None)
        {
            throw new ArgumentException("Use another constructor to create a custom dialog button", nameof(preset));
        }

        Preset = preset;
        Name = preset.ToString();
        Alignment = alignment;
        Disabled = disabled;
        Label = label?.Trim();
        Icon = icon;
        Variation = variation;
        Cancel = cancel;
    }

    /// <summary>
    /// Кнопка подтверждения для окна <c>AutoConfirm</c> у <see cref="JoinButton"/>: пресет, подпись и вариант
    /// берутся у самой кнопки.
    /// </summary>
    /// <param name="self">Кнопка, действие которой подтверждается.</param>
    public static DialogButton FromJoinButton(JoinButton self)
    {
        if (self.Preset != ButtonPreset.None)
        {
            return new DialogButton(self.Preset, label: self.Label, variation: self.ExplicitVariation);
        }
        else
        {
            // У кнопки из одной иконки подписи нет, а кнопке подтверждения в диалоге она нужна:
            // берём подсказку — это и есть имя действия («Удалить»).
            var label = string.IsNullOrWhiteSpace(self.Label) ? self.Title : self.Label;
            return new DialogButton(name: "button", label: string.IsNullOrWhiteSpace(label) ? "Да" : label, variation: self.ExplicitVariation);
        }
    }
}
