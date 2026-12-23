using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Многострочное поле ввода текста. В отличие от <see cref="JoinTextInput"/> — несколько строк,
/// ограничение длины со счётчиком, режим только для чтения и кнопка копирования содержимого;
/// пробелы по краям не обрезает. Для текста с Markdown-разметкой — <see cref="JoinMarkdownTextArea"/>:
/// то же поле с подсказкой о разметке.
/// <para>
/// Режим: гибридный. Без Blazor-рантайма поле постится нативно (имя — <see cref="Name"/> или из
/// <see cref="ValueExpression"/>), в интерактивном острове поверх работают привязка <c>@bind-Value</c>,
/// уведомление <c>EditContext</c>, счётчик длины и кнопка копирования.
/// </para>
/// </summary>
[RenderCategory(RenderCategory.Hybrid)]
public partial class JoinTextArea : IDisposable
{
    [Inject]
    private IJSRuntime JSRuntime { get; set; } = null!;

    [CascadingParameter]
    private EditContext? EditContext { get; set; }

    /// <summary>Сообщение валидации строки <see cref="JoinFormRowFor{T}"/>: на него ссылается <c>aria-describedby</c>.</summary>
    [CascadingParameter]
    private FormRowValidation? RowValidation { get; set; }

    [CascadingParameter]
    private FormRowLabelTarget? LabelTarget { get; set; }

    /// <summary>Область имён формы (<see cref="InputNameScope"/>): квалифицирует производное имя поля.</summary>
    [CascadingParameter]
    private InputNameScope? NameScope { get; set; }

    /// <summary>
    /// Текст поля. Изменение снаружи (очистка после отправки, подстановка шаблона) отражается в поле
    /// и в счётчике; перерисовка родителя с прежним значением набранный текст не стирает.
    /// Поле перезаписывается, только когда родитель передал значение, отличное от прошлого переданного:
    /// присвоить то же самое (сбросить односторонний <c>Value=""</c> снова в <c>""</c>, вернуть
    /// из <see cref="ValueChanged"/> нормализованный текст, совпавший с прежним <c>Value</c>) поле не перезапишет.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public string Value { get; set; } = "";

    /// <summary>Вызывается с новым текстом, когда пользователь закончил ввод (событие <c>change</c>).</summary>
    [Parameter]
    public EventCallback<string> ValueChanged { get; set; }

    /// <summary>
    /// Привязываемое свойство: из него берутся имя поля и поле для <see cref="EditContext"/>.
    /// Без него компонент работает, но не сообщает форме об изменениях.
    /// </summary>
    [Parameter]
    public Expression<Func<string>>? ValueExpression { get; set; }

    /// <summary>
    /// Имя поля формы. Нужно для постинга поля из MVC-формы; при null берётся имя из
    /// <see cref="ValueExpression"/>, если оно задано.
    /// </summary>
    [Parameter]
    public string? Name { get; set; }

    /// <summary>Текст-подсказка в пустом поле (атрибут <c>placeholder</c>).</summary>
    [Parameter]
    public string? Placeholder { get; set; }

    /// <summary>
    /// Высота поля в строках (атрибут <c>rows</c>). В браузерах с поддержкой CSS <c>field-sizing</c>
    /// это минимальная высота: поле растёт по мере ввода текста (до 75% высоты окна, дальше — прокрутка).
    /// </summary>
    [Parameter]
    public int Rows { get; set; } = 4;

    /// <summary>Поле только для чтения (атрибут <c>readonly</c>): текст можно выделить и скопировать, но не изменить; постится.</summary>
    [Parameter]
    public bool ReadOnly { get; set; }

    /// <summary>
    /// Неактивное поле (атрибут <c>disabled</c>): не редактируется и обычной формой не постится.
    /// Внутри <c>&lt;fieldset disabled&gt;</c> поле отключает сам браузер.
    /// </summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>
    /// Обязательное поле: рендерит атрибуты <c>data-val-*</c> и span для сообщения —
    /// клиентскую валидацию jquery.validate.unobtrusive (подключена в Portal), — и <c>aria-required</c>.
    /// Без параметра поле обязательно, если на свойстве из <see cref="ValueExpression"/> стоит <c>[Required]</c>.
    /// </summary>
    [Parameter]
    public bool Required { get; set; }

    /// <summary>
    /// Сообщение об ошибке обязательности для <c>data-val-required</c>. Если у <c>[Required]</c> на свойстве
    /// задан свой <c>ErrorMessage</c>, берётся он.
    /// </summary>
    [Parameter]
    public string RequiredMessage { get; set; } = "Это поле обязательно к заполнению";

    /// <summary>Показать в правом верхнем углу поля кнопку копирования текста в буфер обмена.</summary>
    [Parameter]
    public bool HasCopyButton { get; set; }

    /// <summary>
    /// Подсказка и имя для экранного диктора у кнопки копирования (<see cref="HasCopyButton"/>).
    /// Пустая строка заменяется текстом по умолчанию: у кнопки из одной иконки должно быть имя.
    /// </summary>
    [Parameter]
    public string CopyButtonLabel { get; set; } = DefaultCopyButtonLabel;

    private const string DefaultCopyButtonLabel = "Скопировать";

    private string ActualCopyButtonLabel
        => string.IsNullOrWhiteSpace(CopyButtonLabel) ? DefaultCopyButtonLabel : CopyButtonLabel;

    /// <summary>Максимальная длина текста; если задана, у поля выводится атрибут <c>maxlength</c>.</summary>
    [Parameter]
    public int? MaxLength { get; set; }

    /// <summary>
    /// Показать под полем счётчик «текущая/максимальная длина» (только вместе с <see cref="MaxLength"/>).
    /// Обновляется при наборе.
    /// </summary>
    [Parameter]
    public bool ShowCounter { get; set; }

    /// <summary>
    /// Прочие атрибуты (<c>id</c>, <c>data-*</c>, <c>aria-*</c>…) — выводятся на <c>textarea</c> и побеждают
    /// собственные (явный <c>aria-required</c> — тоже). Переданный <c>class</c> дописывается к собственному,
    /// явный <c>id</c> получает подпись <see cref="JoinFormRowFor{T}"/>.
    /// </summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    private string? EffectiveName => InputNameScope.Resolve(Name, NameScope, fieldIdentifier, ValueExpression);

    private string RootClass => HasCopyButton ? "join-text-area join-text-area--copyable" : "join-text-area";

    private string ControlClass => AttributeClass.Merge("join-input join-text-area__control", AdditionalAttributes);

    private FieldIdentifier fieldIdentifier;
    private FieldRequirement requirement;
    private FieldValidation validation = null!;
    private string internalValue = "";
    // Последнее значение Value от родителя: поле перезаписывается, только когда родитель его поменял.
    private string? lastValue;
    private int liveLength;
    private string? inputId;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        // Value бывает null: @bind-Value к string? в вью-моделях.
        var value = Value ?? "";
        // Перезаписываем только если родитель поменял Value: при перерисовке с прежним значением
        // (односторонний Value в форме, которая постится целиком) набранный текст не теряется.
        if (lastValue != value)
        {
            internalValue = value;
            liveLength = value.Length;
            lastValue = value;
        }
        if (ValueExpression is not null)
        {
            fieldIdentifier = FieldIdentifier.Create(ValueExpression);
        }
        inputId = LabelTarget?.Claim(this, FormRowLabelTarget.ExplicitId(AdditionalAttributes));
        requirement = FieldRequirement.Resolve(Required, RequiredMessage, ValueExpression);
        validation ??= new FieldValidation(this, StateHasChanged);
        validation.Update(EditContext, RowValidation, EffectiveName ?? inputId, claimRow: ValueExpression is not null);
    }

    /// <summary>Отписывает поле от валидации формы и возвращает сообщение строки.</summary>
    public void Dispose() => validation?.Dispose();

    private async Task UpdateValue(ChangeEventArgs eventArgs)
    {
        internalValue = (string?)eventArgs.Value ?? "";
        liveLength = internalValue.Length;
        await ValueChanged.InvokeAsync(internalValue);
        if (ValueExpression is not null)
        {
            EditContext?.NotifyFieldChanged(fieldIdentifier);
        }
    }

    private void UpdateCounter(ChangeEventArgs eventArgs)
        => liveLength = ((string?)eventArgs.Value ?? "").Length;

    private async Task CopyToClipboardAsync()
    {
        try
        {
            await JSRuntime.InvokeVoidAsync("navigator.clipboard.writeText", internalValue);
        }
        catch (JSDisconnectedException)
        {
            // Circuit уже закрыт — копировать некуда.
        }
    }
}
