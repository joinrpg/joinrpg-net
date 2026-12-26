using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Выбор одного значения enum радиокнопками: все варианты видны сразу, у каждого — подпись из
/// <c>[Display(Name)]</c> и пояснение из <c>[Display(Description)]</c>. Подходит, когда вариантов немного
/// и пояснения важны для выбора. Для длинного списка — выпадающий <see cref="JoinEnumTypedSelector{TValue}"/>
/// (пояснение — подстрочником) или нативный <see cref="JoinEnumSelector{TValue}"/>.
/// </summary>
/// <remarks>
/// <para>Режим: гибридный.</para>
/// <para>
/// Без Blazor радиокнопки постятся нативно: <c>name</c> — из <see cref="Name"/> или <see cref="ValueExpression"/>,
/// значение — имя элемента enum. В интерактивном острове выбор приходит через <see cref="ValueChanged"/> и
/// уведомляет <see cref="Microsoft.AspNetCore.Components.Forms.EditContext"/>.
/// </para>
/// <para>
/// В строке <see cref="JoinFormRow"/> / <see cref="JoinFormRowFor{T}"/> группа получает доступное имя от подписи строки
/// (<c>role="radiogroup"</c> + <c>aria-labelledby</c>): у группы нет одного контрола, на который мог бы указывать
/// <c>&lt;label for&gt;</c>.
/// </para>
/// </remarks>
[RenderCategory(RenderCategory.Hybrid)]
public partial class JoinEnumRadioGroup<TValue> : IDisposable where TValue : struct, Enum
{
    [CascadingParameter]
    private EditContext? EditContext { get; set; }

    /// <summary>Сообщение валидации строки <see cref="JoinFormRowFor{T}"/>: на него ссылается <c>aria-describedby</c>.</summary>
    [CascadingParameter]
    private FormRowValidation? RowValidation { get; set; }

    [CascadingParameter]
    private InputNameScope? NameScope { get; set; }

    [CascadingParameter]
    private FormRowLabelTarget? LabelTarget { get; set; }

    /// <summary>Выбранное значение. Изменение снаружи отмечает другой вариант.</summary>
    [Parameter]
    public TValue Value { get; set; }

    /// <summary>Вызывается с новым значением, когда пользователь выбирает вариант.</summary>
    [Parameter]
    public EventCallback<TValue> ValueChanged { get; set; }

    /// <summary>
    /// Выражение привязки (задаётся <c>@bind-Value</c>). Из него берутся имя поля формы и поле для
    /// <see cref="Microsoft.AspNetCore.Components.Forms.EditContext"/>. Без него компонент работает, но не
    /// уведомляет <c>EditContext</c> об изменении.
    /// </summary>
    [Parameter]
    public Expression<Func<TValue>>? ValueExpression { get; set; }

    /// <summary>
    /// Имя поля формы, общее для всех радиокнопок группы. Если задано — побеждает имя из
    /// <see cref="ValueExpression"/> и префикс формы (<see cref="JoinEditForm"/>). Без обоих радиокнопки
    /// получают сгенерированное общее имя: браузер группирует их и переключает стрелками, но такое поле
    /// не связывается с моделью при постинге.
    /// <para>
    /// Радиокнопки с одним <c>name</c> в одной форме (или вне форм) браузер считает одной группой: выбор в одной
    /// группе снимает отметку в другой, и отметки расходятся с привязанным значением (у групп над одним полем
    /// выбор срабатывает только со второго клика). Если в одной форме или вне форм несколько групп привязаны
    /// к полям с одинаковым именем, задайте каждой свой <see cref="Name"/>.
    /// </para>
    /// </summary>
    [Parameter]
    public string? Name { get; set; }

    /// <summary>Какие значения показывать; <c>null</c> — все значения enum. Порядок списка сохраняется.</summary>
    [Parameter]
    public IReadOnlyCollection<TValue>? Items { get; set; }

    /// <summary>
    /// Отключить все варианты. Выбранное значение при этом всё равно постится — скрытым полем.
    /// Внутри <c>&lt;fieldset disabled&gt;</c> варианты отключает сам браузер.
    /// </summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>
    /// Обязательный выбор: выводит <c>aria-required</c> на группу (<c>role="radiogroup"</c>) для экранного диктора.
    /// Без параметра выбор обязателен, если на свойстве из <see cref="ValueExpression"/> стоит <c>[Required]</c>.
    /// Клиентской валидации (<c>data-val-*</c>) нет: какой-то вариант enum выбран всегда.
    /// </summary>
    [Parameter]
    public bool Required { get; set; }

    /// <summary>
    /// Прочие атрибуты корня группы (у группы нет одного нативного контрола). Переданный <c>class</c>
    /// дописывается к <c>join-enum-radio-group</c>.
    /// </summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    // Guid, а не счётчик: статические корни нумерует сервер, острова — WASM, и счётчики совпали бы.
    private string GeneratedName { get; } = $"join-enum-radio-group-{Guid.NewGuid():N}";

    private FieldIdentifier fieldIdentifier;
    private string? labelId;
    private FieldRequirement requirement;
    private FieldValidation validation = null!;

    private string EffectiveName
        => InputNameScope.Resolve(Name, NameScope, fieldIdentifier, ValueExpression) ?? GeneratedName;

    private string RootClass
    {
        get
        {
            var extra = AdditionalAttributes?.GetValueOrDefault("class")?.ToString();
            return string.IsNullOrWhiteSpace(extra) ? "join-enum-radio-group" : "join-enum-radio-group " + extra;
        }
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        // Пересоздаём при каждом вызове — модель формы может быть заменена.
        fieldIdentifier = ValueExpression is null ? default : FieldIdentifier.Create(ValueExpression);
        labelId = LabelTarget?.ClaimLabelledBy(this);
        requirement = FieldRequirement.Resolve(Required, requiredMessage: null, ValueExpression);
        validation ??= new FieldValidation(this, StateHasChanged);
        validation.Update(EditContext, RowValidation, EffectiveName, claimRow: ValueExpression is not null);
    }

    /// <summary>Отписывает поле от валидации формы и возвращает сообщение строки.</summary>
    public void Dispose() => validation?.Dispose();

    private async Task UpdateSelected(ChangeEventArgs eventArgs)
    {
        await ValueChanged.InvokeAsync(Enum.Parse<TValue>(eventArgs.Value!.ToString()!));
        if (ValueExpression is not null)
        {
            EditContext?.NotifyFieldChanged(fieldIdentifier);
        }
    }
}
