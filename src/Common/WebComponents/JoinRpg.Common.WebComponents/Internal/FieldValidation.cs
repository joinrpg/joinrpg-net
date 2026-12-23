using Microsoft.AspNetCore.Components.Forms;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Невалидное состояние поля ввода (стандарт 17): поле невалидно, пока у его <see cref="FieldIdentifier"/> есть
/// сообщения в каскадном <see cref="EditContext"/>. Поля пакета не наследуют <c>InputBase</c>, поэтому подписку на
/// изменение валидации и связь с сообщением строки <see cref="JoinFormRowFor{T}"/> делает этот объект — один на все
/// поля. Компонент создаёт его со своим <c>StateHasChanged</c>, на каждом <c>OnParametersSet</c> вызывает
/// <see cref="Update"/> и освобождает в <c>Dispose</c>.
/// </summary>
/// <param name="component">Компонент поля: им поле забирает сообщение строки (<see cref="FormRowValidation.Claim"/>).</param>
/// <param name="onValidationStateChanged">Перерисовка компонента при изменении валидации формы.</param>
internal sealed class FieldValidation(object component, Action onValidationStateChanged) : IDisposable
{
    private readonly EventHandler<ValidationStateChangedEventArgs> handler = (_, _) => onValidationStateChanged();
    private EditContext? editContext;
    private FormRowValidation? row;

    /// <summary>id сообщения строки формы, забранного полем; null — поле не в <see cref="JoinFormRowFor{T}"/> или не забрало его.</summary>
    public string? RowMessageId { get; private set; }

    /// <summary>
    /// Подписаться на валидацию контекста формы (отписавшись от прежнего, если контекст сменился) и забрать сообщение
    /// строки формы — или вернуть его, если поле больше не должно на него ссылаться.
    /// </summary>
    /// <param name="context">Каскадный контекст формы.</param>
    /// <param name="rowValidation">Каскадное сообщение строки <see cref="JoinFormRowFor{T}"/>.</param>
    /// <param name="inputName"><c>name</c> поля: строка выводит его в <c>data-valmsg-for</c> для jquery.validate.</param>
    /// <param name="claimRow">
    /// Забирать ли сообщение строки: только поле, привязанное к модели (<c>ValueExpression</c>), — не внутренний
    /// контрол составного поля и не скрытое поле.
    /// </param>
    public void Update(EditContext? context, FormRowValidation? rowValidation, string? inputName, bool claimRow)
    {
        Attach(context);

        if (!ReferenceEquals(row, rowValidation))
        {
            row?.Release(component);
            row = rowValidation;
        }

        if (claimRow)
        {
            RowMessageId = row?.Claim(component, inputName);
        }
        else
        {
            row?.Release(component);
            RowMessageId = null;
        }
    }

    /// <summary>Подписаться на валидацию контекста формы без связи со строкой (так делает само сообщение строки).</summary>
    public void Attach(EditContext? context)
    {
        if (ReferenceEquals(editContext, context))
        {
            return;
        }

        if (editContext is not null)
        {
            editContext.OnValidationStateChanged -= handler;
        }

        editContext = context;
        if (editContext is not null)
        {
            editContext.OnValidationStateChanged += handler;
        }
    }

    /// <summary>Есть ли у поля сообщения валидации. Без контекста формы или привязки поле валидно.</summary>
    public bool IsInvalid(in FieldIdentifier field)
        => editContext is not null && field.Model is not null && !editContext.IsValid(field);

    /// <summary>Сообщения валидации поля; без контекста формы или привязки — ни одного.</summary>
    public IEnumerable<string> Messages(FieldIdentifier field)
        => editContext is not null && field.Model is not null ? editContext.GetValidationMessages(field) : [];

    /// <summary>Значение <c>aria-invalid</c>: только у невалидного поля, у валидного атрибута нет.</summary>
    public string? AriaInvalid(in FieldIdentifier field) => IsInvalid(field) ? "true" : null;

    /// <summary>
    /// Значение <c>aria-describedby</c>: у невалидного поля к переданному в <paramref name="attributes"/> дописывается
    /// id сообщения строки формы (<see cref="RowMessageId"/>), а не заменяет его. В разметке атрибут ставится после
    /// <c>@attributes</c>, как <c>class</c>. Если прочие атрибуты поля выводятся на другой элемент, передайте null.
    /// </summary>
    public string? AriaDescribedBy(in FieldIdentifier field, IReadOnlyDictionary<string, object>? attributes = null)
    {
        var passed = attributes?.TryGetValue("aria-describedby", out var value) == true ? value?.ToString() : null;
        if (RowMessageId is null || !IsInvalid(field))
        {
            return string.IsNullOrWhiteSpace(passed) ? null : passed;
        }

        return string.IsNullOrWhiteSpace(passed) ? RowMessageId : $"{passed} {RowMessageId}";
    }

    /// <summary>Отписаться от валидации формы и вернуть сообщение строки.</summary>
    public void Dispose()
    {
        Attach(null);
        row?.Release(component);
        row = null;
        RowMessageId = null;
    }
}
