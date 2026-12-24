using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Галочка «да/нет» — поле ввода для <see cref="bool"/>. Для выбора одного из нескольких значений enum —
/// <see cref="JoinEnumRadioGroup{TValue}"/> или <see cref="JoinEnumSelector{TEnum}"/>, для текста — <see cref="JoinTextInput"/>.
/// </summary>
/// <remarks>
/// <para>Режим: гибридный.</para>
/// <para>
/// Классическая схема MVC: checkbox со значением true стоит ПЕРЕД hidden. MVC биндит bool по первому значению,
/// поэтому отмеченная галочка постит ["true", "false"], снятая — ["false"]. Так правка галочки доходит до сервера
/// и без JS — пока остров пререндерен, а WASM ещё не загрузился.
/// Отключённый checkbox не постится, поэтому тогда hidden несёт текущее значение, а не false.
/// </para>
/// <para>
/// Статик-безопасен: в статическом SSR обработчик @onchange не рендерится, а пара checkbox+hidden
/// постится нативно, поэтому контрол пригоден для статических форм (в т.ч. внутри <see cref="JoinEditForm"/> Static).
/// Для постинга нужно имя поля: явный <see cref="Name"/> или <see cref="ValueExpression"/> (<c>@bind-Value</c> задаёт
/// его сам; в <see cref="JoinEditForm"/> Static имя — полный путь, <c>Input.RulesApproved</c>).
/// </para>
/// </remarks>
[RenderCategory(RenderCategory.Hybrid)]
public partial class JoinCheckbox : IDisposable
{
    [CascadingParameter]
    private EditContext? EditContext { get; set; }

    /// <summary>Сообщение валидации строки <see cref="JoinFormRowFor{T}"/>: на него ссылается <c>aria-describedby</c>.</summary>
    [CascadingParameter]
    private FormRowValidation? RowValidation { get; set; }

    /// <summary>
    /// Отмечена ли галочка. Изменение снаружи отражается в галочке; если родитель перерисовался с прежним
    /// значением, выбор пользователя не сбрасывается.
    /// </summary>
    [Parameter]
    public bool Value { get; set; }

    /// <summary>Вызывается с новым значением, когда пользователь отмечает или снимает галочку.</summary>
    [Parameter]
    public EventCallback<bool> ValueChanged { get; set; }

    /// <summary>
    /// Выражение привязки (задаётся <c>@bind-Value</c>). Из него берутся имя поля формы и поле
    /// для <see cref="Microsoft.AspNetCore.Components.Forms.EditContext"/>. Без него компонент работает, но не
    /// уведомляет <c>EditContext</c> об изменении и без явного <see cref="Name"/> не постится.
    /// </summary>
    [Parameter]
    public Expression<Func<bool>>? ValueExpression { get; set; }

    /// <summary>
    /// Имя поля формы. Если задано — побеждает имя из <see cref="ValueExpression"/> и префикс формы
    /// (<see cref="JoinEditForm"/>); иначе имя выводится из <see cref="ValueExpression"/>.
    /// </summary>
    [Parameter]
    public string? Name { get; set; }

    /// <summary>
    /// Неактивная галочка: не переключается, а её текущее значение постится скрытым полем
    /// (отключённый чекбокс браузер не постит).
    /// </summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>
    /// Галочку обязательно отметить: выводит <c>aria-required</c> для экранного диктора. Без параметра галочка
    /// обязательна, если на свойстве из <see cref="ValueExpression"/> стоит <see cref="BooleanRequiredAttribute"/>
    /// (обычный <c>[Required]</c> на <see cref="bool"/> выполнен всегда и обязательности не даёт).
    /// Клиентской валидации нет: jquery.validate.unobtrusive правило <c>required</c> к чекбоксам не применяет.
    /// </summary>
    [Parameter]
    public bool Required { get; set; }

    /// <summary>
    /// Атрибуты видимого чекбокса; побеждают собственные (явный <c>aria-required</c> — тоже).
    /// Переданный <c>class</c> дописывается к <c>join-checkbox</c>.
    /// </summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    [CascadingParameter]
    private FormRowLabelTarget? LabelTarget { get; set; }

    /// <summary>Область имён формы (<see cref="InputNameScope"/>): квалифицирует производное имя поля.</summary>
    [CascadingParameter]
    private InputNameScope? NameScope { get; set; }

    private string? EffectiveName => InputNameScope.Resolve(Name, NameScope, fieldIdentifier, ValueExpression);

    private string CssClass => AttributeClass.Merge("join-checkbox", AdditionalAttributes);

    private FieldIdentifier fieldIdentifier;

    private FieldRequirement requirement;

    private FieldValidation validation = null!;

    private bool internalValue;

    /// <summary>Значение <see cref="Value"/> при прошлой установке параметров: с ним сравниваем, менял ли его родитель.</summary>
    private bool? lastValue;

    private string? inputId;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        // Перезаписываем только если родитель поменял Value: при перерисовке с прежним значением
        // (односторонний Value без ValueChanged) выбор пользователя не теряется.
        if (lastValue != Value)
        {
            internalValue = Value;
            lastValue = Value;
        }
        if (ValueExpression is not null)
        {
            fieldIdentifier = FieldIdentifier.Create(ValueExpression);
        }
        inputId = LabelTarget?.Claim(this, FormRowLabelTarget.ExplicitId(AdditionalAttributes));
        // Сообщение не нужно: клиентской валидации у галочки нет.
        requirement = FieldRequirement.Resolve(Required, requiredMessage: null, ValueExpression);
        validation ??= new FieldValidation(this, StateHasChanged);
        validation.Update(EditContext, RowValidation, EffectiveName, claimRow: ValueExpression is not null);
    }

    /// <summary>Отписывает поле от валидации формы и возвращает сообщение строки.</summary>
    public void Dispose() => validation?.Dispose();

    private async Task UpdateValue(ChangeEventArgs eventArgs)
    {
        internalValue = eventArgs.Value is bool isChecked ? isChecked : !internalValue;
        await ValueChanged.InvokeAsync(internalValue);
        if (ValueExpression is not null)
        {
            EditContext?.NotifyFieldChanged(fieldIdentifier);
        }
    }
}
