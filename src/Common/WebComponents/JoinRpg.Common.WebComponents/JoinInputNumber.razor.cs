using System.Globalization;
using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// <para>
/// Поле ввода числа (<c>input type="number"</c>) для <c>int</c>, <c>long</c>, <c>short</c>, <c>float</c>,
/// <c>double</c>, <c>decimal</c> и их nullable-вариантов. В отличие от <see cref="JoinTextInput"/> разбирает ввод
/// в число (точка — разделитель дробной части, независимо от языка): при непонятном вводе значение nullable-поля —
/// <c>null</c>, у остальных не меняется, а в <c>EditContext</c> уходит ошибка <see cref="ParsingErrorMessage"/>.
/// </para>
/// <para>
/// Режим: гибридный. Без Blazor-рантайма поле постится нативно (имя — <see cref="Name"/> или из
/// <see cref="ValueExpression"/>), в интерактивном острове поверх работают привязка <c>@bind-Value</c>
/// и уведомление <c>EditContext</c>.
/// </para>
/// </summary>
/// <typeparam name="TValue">Числовой тип значения.</typeparam>
[RenderCategory(RenderCategory.Hybrid)]
public partial class JoinInputNumber<TValue> : IDisposable
{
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
    /// Число в поле. Изменение снаружи отражается в поле; перерисовка с прежним значением
    /// не стирает набранное (в том числе непонятный ввод после ошибки разбора).
    /// </summary>
    [Parameter]
    public TValue Value { get; set; } = default!;

    /// <summary>Вызывается с новым числом, когда пользователь закончил ввод (событие <c>change</c>).</summary>
    [Parameter]
    public EventCallback<TValue> ValueChanged { get; set; }

    /// <summary>
    /// Привязываемое свойство (задаётся <c>@bind-Value</c>): из него берутся имя поля, поле для <c>EditContext</c>
    /// (туда же уходит ошибка разбора) и обязательность по <c>[Required]</c>. Без него компонент работает,
    /// но не сообщает форме об изменениях и ошибках.
    /// </summary>
    [Parameter]
    public Expression<Func<TValue>>? ValueExpression { get; set; }

    /// <summary>
    /// Имя поля формы. Если задано — побеждает имя из <see cref="ValueExpression"/> и префикс формы
    /// (<see cref="JoinEditForm"/>); иначе имя выводится из <see cref="ValueExpression"/>.
    /// </summary>
    [Parameter]
    public string? Name { get; set; }

    /// <summary>
    /// Наименьшее допустимое число (атрибут <c>min</c>). Выводится, только если параметр передан: для
    /// ненуллимого <typeparamref name="TValue"/> так отличается «не задан» от осознанного <c>Min="0"</c>.
    /// </summary>
    /// <remarks>Сеттер только запоминает, что параметр передан, значение не меняет — поэтому BL0007 подавлен.</remarks>
#pragma warning disable BL0007
    [Parameter]
    public TValue? Min
    {
        get;
        set
        {
            minProvided = true;
            field = value;
        }
    }

    /// <summary>Наибольшее допустимое число (атрибут <c>max</c>); выводится, только если параметр передан, как <see cref="Min"/>.</summary>
    [Parameter]
    public TValue? Max
    {
        get;
        set
        {
            maxProvided = true;
            field = value;
        }
    }
#pragma warning restore BL0007

    private bool minProvided;
    private bool maxProvided;

    /// <summary>Сообщение об ошибке в <c>EditContext</c>, если ввод не разобрался в число.</summary>
    [Parameter]
    public string ParsingErrorMessage { get; set; } = "Укажите число";

    /// <summary>
    /// Неактивное поле (атрибут <c>disabled</c>): не редактируется и обычной формой не постится.
    /// Внутри <c>&lt;fieldset disabled&gt;</c> поле отключает сам браузер.
    /// </summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Поле только для чтения (атрибут <c>readonly</c>): число видно, но не меняется; постится.</summary>
    [Parameter]
    public bool ReadOnly { get; set; }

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

    /// <summary>
    /// Прочие атрибуты (<c>id</c>, <c>step</c>, <c>aria-*</c>, <c>data-*</c>…) — выводятся на <c>input</c> и
    /// побеждают собственные. Переданный <c>class</c> дописывается к собственному, явный <c>id</c> получает
    /// подпись <see cref="JoinFormRowFor{T}"/>.
    /// </summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    /// <summary>
    /// В поле набрано то, что не разобралось в число. У nullable-поля <see cref="Value"/> при этом <c>null</c>, как у
    /// пустого: по этому свойству форма отличает их, прежде чем подставлять значение по умолчанию.
    /// </summary>
    public bool HasParsingError { get; private set; }

    private string displayValue = "";
    private string? inputId;
    private object? previousValue;

    /// <summary>Число, которое ошибка разбора заменила на <c>null</c>, пока родитель не прислал новое значение.</summary>
    private object? replacedValue;

    private FieldIdentifier fieldIdentifier;
    private ValidationMessageStore? messages;
    private FieldRequirement requirement;
    private FieldValidation validation = null!;

    private string CssClass => AttributeClass.Merge("join-input join-input-number", AdditionalAttributes);

    private string? InputName => InputNameScope.Resolve(Name, NameScope, fieldIdentifier, ValueExpression);

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        // Перезаписываем отображаемое значение только если значение поменяли снаружи —
        // иначе не ввести число посимвольно и не оставить сырое значение после ошибки парсинга.
        // Перерисовка каскада формы приносит сначала прежнее значение параметра и лишь затем null от ошибки
        // разбора: прежнее — не правка снаружи, ошибку и сырой ввод оно не сбрасывает.
        var isStaleValue = replacedValue is not null && Equals(Value, replacedValue);
        if (!isStaleValue)
        {
            replacedValue = null;
        }
        if (!isStaleValue && !Equals(Value, previousValue))
        {
            displayValue = Format(Value) ?? "";
            previousValue = Value;
            // Число поменяли снаружи — ошибка разбора прежнего ввода больше не про него
            HasParsingError = false;
            messages?.Clear(fieldIdentifier);
        }
        inputId = LabelTarget?.Claim(this, FormRowLabelTarget.ExplicitId(AdditionalAttributes))
            ?? FormRowLabelTarget.ExplicitId(AdditionalAttributes);
        if (EditContext is not null && messages is null)
        {
            messages = new ValidationMessageStore(EditContext);
        }
        // Пересоздаём при каждом вызове: родитель может подменить модель формы.
        fieldIdentifier = ValueExpression is not null ? FieldIdentifier.Create(ValueExpression) : default;
        requirement = FieldRequirement.Resolve(Required, RequiredMessage, ValueExpression);
        validation ??= new FieldValidation(this, StateHasChanged);
        validation.Update(EditContext, RowValidation, InputName ?? inputId, claimRow: ValueExpression is not null);
    }

    /// <summary>Отписывает поле от валидации формы и возвращает сообщение строки.</summary>
    public void Dispose() => validation?.Dispose();

    private async Task UpdateValue(ChangeEventArgs eventArgs)
    {
        var raw = (string?)eventArgs.Value;
        if (ValueExpression is not null)
        {
            messages?.Clear(fieldIdentifier);
        }

        if (TryParseValue(raw, out var parsed) || IsNullable)
        {
            // Непарсабельный ввод у nullable-поля считаем пустым значением, но не молча: «2.5» в целом поле
            // иначе сохранилось бы как «не указано». Сырое остаётся в поле, как и у остальных типов.
            displayValue = raw ?? "";
            HasParsingError = parsed is null && !string.IsNullOrWhiteSpace(raw);
            replacedValue = HasParsingError ? Value : null;
            if (HasParsingError)
            {
                previousValue = null;
                if (ValueExpression is not null)
                {
                    messages?.Add(fieldIdentifier, ParsingErrorMessage);
                }
            }
            await ValueChanged.InvokeAsync(parsed!);
            NotifyFieldChanged();
        }
        else
        {
            // Значение не меняем, сырое остаётся в поле, ошибка уходит в EditContext
            displayValue = raw ?? "";
            HasParsingError = true;
            if (ValueExpression is not null)
            {
                messages?.Add(fieldIdentifier, ParsingErrorMessage);
            }
        }

        // Ошибка разбора появилась или ушла — сообщение строки и aria-invalid должны это увидеть (стандарт 17).
        if (ValueExpression is not null && messages is not null)
        {
            EditContext?.NotifyValidationStateChanged();
        }
    }

    private void NotifyFieldChanged()
    {
        if (ValueExpression is not null)
        {
            EditContext?.NotifyFieldChanged(fieldIdentifier);
        }
    }

    private static bool IsNullable => Nullable.GetUnderlyingType(typeof(TValue)) is not null;

    private static bool TryParseValue(string? raw, out TValue? result)
    {
        var targetType = Nullable.GetUnderlyingType(typeof(TValue)) ?? typeof(TValue);
        var style = targetType == typeof(float) || targetType == typeof(double) || targetType == typeof(decimal)
            ? NumberStyles.Number
            : NumberStyles.Integer;
        var culture = CultureInfo.InvariantCulture;

        bool success;
        object? parsed;
        switch (Type.GetTypeCode(targetType))
        {
            case TypeCode.Int32:
                success = int.TryParse(raw, style, culture, out var intValue);
                parsed = intValue;
                break;
            case TypeCode.Int64:
                success = long.TryParse(raw, style, culture, out var longValue);
                parsed = longValue;
                break;
            case TypeCode.Int16:
                success = short.TryParse(raw, style, culture, out var shortValue);
                parsed = shortValue;
                break;
            case TypeCode.Single:
                success = float.TryParse(raw, style, culture, out var floatValue);
                parsed = floatValue;
                break;
            case TypeCode.Double:
                success = double.TryParse(raw, style, culture, out var doubleValue);
                parsed = doubleValue;
                break;
            case TypeCode.Decimal:
                success = decimal.TryParse(raw, style, culture, out var decimalValue);
                parsed = decimalValue;
                break;
            default:
                throw new InvalidOperationException($"Тип {targetType} не поддерживается.");
        }

        result = success ? (TValue?)parsed : default;
        return success;
    }

    private static string? Format(TValue? value) => value is null ? null : Convert.ToString(value, CultureInfo.InvariantCulture);
}
