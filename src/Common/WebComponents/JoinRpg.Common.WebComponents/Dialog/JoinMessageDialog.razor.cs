using System.Diagnostics;
using Microsoft.AspNetCore.Components;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Модальное сообщение поверх <see cref="JoinDialog"/>: иконка вида сообщения, текст и готовые заголовок и кнопки.
/// Вид (<see cref="Type"/>) задаёт заголовок, иконку и кнопки по умолчанию, <see cref="Variation"/> — цвет иконки.
/// Соседи: <see cref="JoinDialog"/> — окно со своей разметкой и футером, <c>JoinFormDialog</c> — окно с формой.
/// </summary>
/// <remarks>
/// Режим: интерактивный. Окно открывают <see cref="ShowModalAsync"/> и <see cref="ShowBoolModalAsync"/>;
/// без интерактивности они бросают <see cref="InvalidOperationException"/>, а кнопки окна, кроме отмены, неактивны.
/// </remarks>
public partial class JoinMessageDialog
{
    /// <summary>
    /// Заголовок окна. Если не задан — по виду сообщения (<see cref="Type"/>): «Ошибка», «Внимание» и т. п.
    /// </summary>
    [Parameter]
    public string? Caption { get; set; }

    /// <summary>
    /// Текст сообщения.
    /// </summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Вид сообщения: задаёт иконку, заголовок и кнопки по умолчанию.
    /// </summary>
    [Parameter]
    public MessageDialogType Type { get; set; }

    /// <summary>
    /// Цвет иконки. Если не задан — по виду сообщения: вопрос и информация — <see cref="VariationStyleEnum.Info"/>,
    /// успех — <see cref="VariationStyleEnum.Success"/>, предупреждение — <see cref="VariationStyleEnum.Warning"/>,
    /// ошибка — <see cref="VariationStyleEnum.Danger"/>. У <see cref="MessageDialogType.None"/> иконки нет.
    /// </summary>
    [Parameter]
    public VariationStyleEnum? Variation { get; set; }

    /// <summary>
    /// Название иконки для экранного диктора. Если не задано — по виду сообщения: «Вопрос», «Ошибка» и т. п.
    /// </summary>
    [Parameter]
    public string? IconLabel { get; set; }

    /// <summary>
    /// Кнопки окна. Если не заданы — по виду сообщения: <see cref="DialogButtons.YesNo"/> у
    /// <see cref="MessageDialogType.Confirmation"/>, <see cref="DialogButtons.Understand"/> у остальных.
    /// </summary>
    /// <seealso cref="DialogButtons"/>
    [Parameter]
    public IReadOnlyCollection<DialogButton>? Buttons { get; set; }

    /// <summary>
    /// Прочие атрибуты — на <c>&lt;dialog&gt;</c> (через <see cref="JoinDialog.AdditionalAttributes"/>);
    /// <c>class</c> дописывается к <c>join-message-dialog</c>. Параметры <see cref="JoinDialog"/> так не передаются —
    /// <see cref="InvalidOperationException"/>: заголовок и кнопки окна задаёт сам компонент.
    /// </summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    private JoinDialog? _dialogRef;

    private string _caption = null!;
    private IReadOnlyCollection<DialogButton> _buttons = null!;
    private Dictionary<string, object> _attributes = null!;
    private JoinIconType? _icon;
    private string? _iconClass;
    private string? _iconLabel;

    private static string GetDefaultCaption(MessageDialogType type)
        => type switch
        {
            MessageDialogType.None => "Сообщение",
            MessageDialogType.Confirmation => "Необходимо подтверждение",
            MessageDialogType.Information => "Информация",
            MessageDialogType.Success => "Успех",
            MessageDialogType.Alert => "Внимание",
            MessageDialogType.Fail => "Ошибка",
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
        };

    private static IReadOnlyCollection<DialogButton> GetDefaultButtons(MessageDialogType type)
        => type switch
        {
            MessageDialogType.Confirmation => DialogButtons.YesNo,
            MessageDialogType.None or MessageDialogType.Information or MessageDialogType.Success
                or MessageDialogType.Alert or MessageDialogType.Fail => DialogButtons.Understand,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
        };

    private static (JoinIconType Icon, VariationStyleEnum Variation, string Label)? GetIcon(MessageDialogType type)
        => type switch
        {
            MessageDialogType.None => null,
            MessageDialogType.Confirmation => (JoinIconType.DialogQuestion, VariationStyleEnum.Info, "Вопрос"),
            MessageDialogType.Information => (JoinIconType.DialogInfo, VariationStyleEnum.Info, "Информация"),
            MessageDialogType.Success => (JoinIconType.DialogSuccess, VariationStyleEnum.Success, "Успех"),
            MessageDialogType.Alert => (JoinIconType.DialogAlert, VariationStyleEnum.Warning, "Внимание"),
            MessageDialogType.Fail => (JoinIconType.DialogFail, VariationStyleEnum.Danger, "Ошибка"),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
        };

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        _caption = Caption ?? GetDefaultCaption(Type);
        _buttons = Buttons ?? GetDefaultButtons(Type);

        var icon = GetIcon(Type);
        _icon = icon?.Icon;
        _iconClass = icon is null ? null : StyleModifiers.Build("join-message-dialog__icon", Variation ?? icon.Value.Variation);
        _iconLabel = icon is null ? null : IconLabel ?? icon.Value.Label;

        _attributes = DialogWrapperAttributes.Build(AdditionalAttributes, "join-message-dialog", nameof(JoinMessageDialog));

        base.OnParametersSet();
    }

    /// <inheritdoc cref="JoinDialog.Close" />
    public void Close()
    {
        Debug.Assert(_dialogRef is not null, $"{nameof(_dialogRef)} should be assigned at this point");
        _dialogRef.Close();
    }

    /// <inheritdoc cref="JoinDialog.ShowModalAsync" />
    public Task<string> ShowModalAsync()
    {
        Debug.Assert(_dialogRef is not null, $"{nameof(_dialogRef)} should be assigned at this point");
        return _dialogRef.ShowModalAsync();
    }

    /// <summary>
    /// Открывает окно с двумя кнопками — подтверждением и отменой — и возвращает выбор пользователя.
    /// Подходит для вида <see cref="MessageDialogType.Confirmation"/> с кнопками по умолчанию («Да»/«Нет») и
    /// для своих <see cref="Buttons"/> из двух кнопок, одна из которых — отмена.
    /// </summary>
    /// <returns>
    /// <c>true</c> — нажата кнопка подтверждения; <c>false</c> — нажата отмена или окно закрыто без кнопки
    /// (крестик, Esc, <see cref="Close"/>).
    /// </returns>
    /// <exception cref="InvalidOperationException">Кнопок не две, нет кнопки отмены или компонент отрисован без интерактивности.</exception>
    public Task<bool> ShowBoolModalAsync()
    {
        Debug.Assert(_dialogRef is not null, $"{nameof(_dialogRef)} should be assigned at this point");
        return _dialogRef.ShowBoolModalAsync();
    }
}
