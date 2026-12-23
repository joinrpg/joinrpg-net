using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// <para>
/// Однострочное поле ввода текста (<c>input</c> типа <c>text</c>, <c>email</c> или <c>hidden</c>) с подсказками
/// вариантов (<c>datalist</c>) и обрезкой пробелов по краям. Для нескольких строк — <see cref="JoinTextArea"/>,
/// для пароля — <see cref="JoinPasswordInput"/>, для чисел — <see cref="JoinInputNumber{TValue}"/>.
/// </para>
/// <para>
/// Режим: гибридный. Без Blazor-рантайма поле постится нативно (имя — <see cref="Name"/> или из
/// <see cref="ValueExpression"/>), обязательность проверяет клиентская валидация портала; в интерактивном
/// острове поверх работают привязка <c>@bind-Value</c> и уведомление <c>EditContext</c>.
/// </para>
/// </summary>
[RenderCategory(RenderCategory.Hybrid)]
public partial class JoinTextInput : IDisposable
{
    [CascadingParameter]
    private EditContext? EditContext { get; set; }

    /// <summary>Сообщение валидации строки <see cref="JoinFormRowFor{T}"/>: на него ссылается <c>aria-describedby</c>.</summary>
    [CascadingParameter]
    private FormRowValidation? RowValidation { get; set; }

    /// <summary>Область имён формы (<see cref="InputNameScope"/>): квалифицирует производное имя поля.</summary>
    [CascadingParameter]
    private InputNameScope? NameScope { get; set; }

    [CascadingParameter]
    private FormRowLabelTarget? LabelTarget { get; set; }

    /// <summary>
    /// Текст поля. Изменение снаружи отражается в поле; в режиме <see cref="Immediate"/> перерисовка
    /// с тем же (обрезанным) значением набранный текст не трогает.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public string Value { get; set; } = "";

    /// <summary>
    /// Вызывается с новым текстом: по окончании ввода (событие <c>change</c>), а в режиме <see cref="Immediate"/> —
    /// на каждое нажатие. При <see cref="Trim"/> текст уже обрезан.
    /// </summary>
    [Parameter]
    public EventCallback<string> ValueChanged { get; set; }

    /// <summary>
    /// Привязываемое свойство (задаётся <c>@bind-Value</c>): из него берутся имя поля, поле для <c>EditContext</c>
    /// и обязательность по <c>[Required]</c>. Без него компонент работает, но не сообщает форме об изменениях.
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
    /// Сообщать о вводе на каждое нажатие (событие <c>input</c>), а не по окончании ввода (событие <c>change</c>).
    /// Пробелы по краям в поле обрезаются только при потере фокуса — иначе не напечатать пробел между словами.
    /// </summary>
    [Parameter]
    public bool Immediate { get; set; } = false;

    /// <summary>Тип поля ввода (атрибут <c>type</c>).</summary>
    [Parameter]
    public TextInputType Type { get; set; } = TextInputType.Text;

    /// <summary>
    /// Обрезать пробелы по краям: наружу (в <see cref="ValueChanged"/>) значение уходит уже обрезанным,
    /// поэтому валидация формы видит то же, что потом сохранит сервер.
    /// </summary>
    [Parameter]
    public bool Trim { get; set; } = true;

    /// <summary>
    /// Неактивное поле (атрибут <c>disabled</c>): не редактируется и обычной формой не постится.
    /// Внутри <c>&lt;fieldset disabled&gt;</c> поле отключает сам браузер.
    /// </summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Поле только для чтения (атрибут <c>readonly</c>): текст можно выделить и скопировать, но не изменить; постится.</summary>
    [Parameter]
    public bool ReadOnly { get; set; }

    /// <summary>
    /// Обязательное поле: рендерит атрибуты <c>data-val-*</c> и span для сообщения —
    /// клиентскую валидацию jquery.validate.unobtrusive (подключена в Portal), — и <c>aria-required</c>.
    /// Без параметра поле обязательно, если на свойстве из <see cref="ValueExpression"/> стоит <c>[Required]</c>.
    /// </summary>
    [Parameter]
    public bool Required { get; set; } = false;

    /// <summary>
    /// Сообщение об ошибке обязательности для <c>data-val-required</c>. Если у <c>[Required]</c> на свойстве
    /// задан свой <c>ErrorMessage</c>, берётся он.
    /// </summary>
    [Parameter]
    public string RequiredMessage { get; set; } = "Это поле обязательно к заполнению";

    /// <summary>
    /// Варианты значений для подсказки ввода (рендерится как datalist, input получает атрибут list).
    /// </summary>
    [Parameter]
    public IReadOnlyCollection<string>? Variants { get; set; }

    /// <summary>
    /// Прочие атрибуты (<c>id</c>, <c>autocomplete</c>, <c>aria-*</c>, <c>data-*</c>…) — выводятся на <c>input</c>
    /// и побеждают собственные (явный <c>aria-required</c> — тоже). Переданный <c>class</c> дописывается к
    /// собственному, явный <c>id</c> получает подпись <see cref="JoinFormRowFor{T}"/>.
    /// </summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    private readonly string variantsListId = $"join-text-input-variants-{Guid.NewGuid():N}";
    private readonly string fallbackId = $"join-text-input-{Guid.NewGuid():N}";

    private FieldIdentifier fieldIdentifier;

    private FieldRequirement requirement;

    private FieldValidation validation = null!;

    private string? AriaInvalid => Type != TextInputType.Hidden ? validation.AriaInvalid(fieldIdentifier) : null;

    private string? AriaDescribedBy => validation.AriaDescribedBy(fieldIdentifier, AdditionalAttributes);

    private string CssClass => AttributeClass.Merge("join-input join-text-input", AdditionalAttributes);

    private string? AriaRequired => Type != TextInputType.Hidden ? requirement.AriaRequired : null;

    private string TypeAttribute => Type switch
    {
        TextInputType.Email => "email",
        TextInputType.Hidden => "hidden",
        _ => "text",
    };

    private string? InputName => InputNameScope.Resolve(Name, NameScope, fieldIdentifier, ValueExpression);

    private string internalValue = "";
    private string? inputId;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        // В режиме Immediate поле держит текст как набран (с пробелом в конце посреди ввода), а наружу ушёл обрезанный.
        // Перезаписываем только если значение поменяли снаружи — иначе не напечатать пробел между словами.
        // Value бывает null: @bind-Value к string? в вью-моделях.
        var value = Value ?? "";
        if (value != Normalize(internalValue))
        {
            internalValue = value;
        }
        inputId = LabelTarget?.Claim(this, FormRowLabelTarget.ExplicitId(AdditionalAttributes))
            ?? FormRowLabelTarget.ExplicitId(AdditionalAttributes)
            ?? Name
            ?? fallbackId;
        if (ValueExpression is not null)
        {
            fieldIdentifier = FieldIdentifier.Create(ValueExpression);
        }
        requirement = FieldRequirement.Resolve(Required, RequiredMessage, ValueExpression);
        validation ??= new FieldValidation(this, StateHasChanged);
        // Внутренний JoinTextInput составного поля (строки JoinUserLinkEditor) ValueExpression не имеет
        // и сообщение строки не забирает.
        validation.Update(EditContext, RowValidation, InputName ?? inputId,
            claimRow: Type != TextInputType.Hidden && ValueExpression is not null);
    }

    /// <summary>Отписывает поле от валидации формы и возвращает сообщение строки.</summary>
    public void Dispose() => validation?.Dispose();

    private async Task UpdateValue(ChangeEventArgs eventArgs)
    {
        var rawValue = (string?)eventArgs.Value ?? "";
        internalValue = Immediate ? rawValue : Normalize(rawValue);
        await ValueChanged.InvokeAsync(Normalize(rawValue));
        if (ValueExpression is not null)
        {
            EditContext?.NotifyFieldChanged(fieldIdentifier);
        }
    }

    private void TrimDisplayedValue() => internalValue = Normalize(internalValue);

    private string Normalize(string value) => Trim ? value.Trim() : value;
}
