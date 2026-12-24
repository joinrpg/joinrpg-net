using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// <para>
/// Поле ввода пароля (<c>input type="password"</c>). В отличие от <see cref="JoinTextInput"/> не выводит значение
/// в разметку, не обрезает пробелы и задаёт <c>autocomplete</c> по назначению (<see cref="Purpose"/>),
/// чтобы браузер и менеджер паролей подставили сохранённый пароль или предложили новый.
/// </para>
/// <para>
/// Отступление от стандарта 12 (намеренное, не «чинить»): <see cref="Value"/> в поле не выводится, поэтому
/// изменение <see cref="Value"/> снаружи в поле не отражается.
/// </para>
/// <para>
/// Режим: гибридный. Без Blazor-рантайма поле постится нативно (имя — <see cref="Name"/> или из
/// <see cref="ValueExpression"/>), в интерактивном острове поверх работают привязка <c>@bind-Value</c>
/// и уведомление <c>EditContext</c>.
/// </para>
/// </summary>
[RenderCategory(RenderCategory.Hybrid)]
public partial class JoinPasswordInput : IDisposable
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
    /// Значение для <c>@bind-Value</c>. В разметку не выводится: при каждом статическом рендере поле пустое,
    /// как у <c>Html.PasswordFor</c>. В интерактивном режиме компонент поэтому не пишет в поле и
    /// программно его не очистить: обнуление <c>Value</c> не сотрёт уже набранный текст.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public string Value { get; set; } = "";

    /// <summary>Введённый пароль, как есть: пробелы по краям не обрезаются.</summary>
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

    /// <summary>
    /// Назначение поля: задаёт <c>autocomplete</c>, по нему браузер и менеджер паролей решают,
    /// подставить сохранённый пароль или предложить новый. Перебить через атрибут нельзя.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public PasswordPurpose Purpose { get; set; }

    /// <summary>Текст-подсказка в пустом поле (атрибут <c>placeholder</c>).</summary>
    [Parameter]
    public string? Placeholder { get; set; }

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
    public bool Required { get; set; } = false;

    /// <summary>
    /// Сообщение об ошибке обязательности для <c>data-val-required</c>. Если у <c>[Required]</c> на свойстве
    /// задан свой <c>ErrorMessage</c>, берётся он.
    /// </summary>
    [Parameter]
    public string RequiredMessage { get; set; } = "Это поле обязательно к заполнению";

    /// <summary>
    /// Прочие атрибуты (<c>id</c>, <c>aria-*</c>, <c>data-*</c>…) — выводятся на <c>input</c> и побеждают
    /// собственные, кроме <c>autocomplete</c> (его задаёт <see cref="Purpose"/>). Переданный <c>class</c>
    /// дописывается к собственному, явный <c>id</c> получает подпись <see cref="JoinFormRowFor{T}"/>.
    /// </summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    private readonly string fallbackId = $"join-password-input-{Guid.NewGuid():N}";

    private FieldIdentifier fieldIdentifier;

    private FieldRequirement requirement;

    private FieldValidation validation = null!;

    private string CssClass => AttributeClass.Merge("join-input join-password-input", AdditionalAttributes);

    private string Autocomplete => Purpose switch
    {
        PasswordPurpose.Current => "current-password",
        PasswordPurpose.New => "new-password",
        _ => throw new ArgumentOutOfRangeException(nameof(Purpose), Purpose, null),
    };

    private string? InputName => InputNameScope.Resolve(Name, NameScope, fieldIdentifier, ValueExpression);

    private string? inputId;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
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
        validation.Update(EditContext, RowValidation, InputName ?? inputId, claimRow: ValueExpression is not null);
    }

    /// <summary>Отписывает поле от валидации формы и возвращает сообщение строки.</summary>
    public void Dispose() => validation?.Dispose();

    private async Task UpdateValue(ChangeEventArgs eventArgs)
    {
        await ValueChanged.InvokeAsync((string?)eventArgs.Value ?? "");
        if (ValueExpression is not null)
        {
            EditContext?.NotifyFieldChanged(fieldIdentifier);
        }
    }
}
