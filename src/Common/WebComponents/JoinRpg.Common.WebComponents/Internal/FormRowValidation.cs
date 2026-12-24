namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Сообщение валидации строки формы <see cref="JoinFormRowFor{T}"/> (стандарт 17). Строка каскадирует этот объект
/// вниз, поле забирает у него id сообщения (<see cref="Claim"/>) для <c>aria-describedby</c> и сообщает своё
/// <c>name</c>: по нему тот же элемент служит местом для сообщения клиентской валидации jquery.validate
/// (<c>data-valmsg-for</c>) — своё место для сообщения полю внутри строки не нужно. Выводит сообщение
/// <see cref="FormRowMessage"/>, он же подписывается на <see cref="Changed"/>.
/// </summary>
internal sealed class FormRowValidation
{
    private object? owner;

    public FormRowValidation(string? fieldName)
    {
        // Guid, а не счётчик — по той же причине, что у FormRowLabelTarget: статические строки нумерует сервер,
        // острова — WASM, и счётчики на одной странице могли бы совпасть.
        MessageId = $"formrow-{fieldName ?? "field"}-{Guid.NewGuid():N}-message";
    }

    /// <summary>id элемента с сообщением валидации.</summary>
    public string MessageId { get; }

    /// <summary><c>name</c> поля, забравшего сообщение: для <c>data-valmsg-for</c>. null — ни одно поле не забрало.</summary>
    public string? InputName { get; private set; }

    /// <summary>Вызывается, когда сменилось <see cref="InputName"/>: сообщение надо перерисовать.</summary>
    public Action? Changed { get; set; }

    /// <summary>
    /// Забрать сообщение строки для поля. Забирает поле, привязанное к модели (<c>ValueExpression</c>), — не
    /// внутренний контрол составного поля. Сообщение достаётся первому забравшему полю; остальным полям строки
    /// возвращается null — они выводят своё место для сообщения, как вне строки.
    /// </summary>
    /// <param name="field">Компонент поля: повторный вызов от него же при перерисовке возвращает тот же id.</param>
    /// <param name="inputName"><c>name</c> поля, по которому jquery.validate ищет место для сообщения.</param>
    /// <returns><see cref="MessageId"/> или null, если сообщение строки уже забрало другое поле.</returns>
    public string? Claim(object field, string? inputName)
    {
        if (owner is not null && !ReferenceEquals(owner, field))
        {
            return null;
        }

        owner = field;
        SetInputName(inputName);
        return MessageId;
    }

    /// <summary>Вернуть сообщение строки: поле удалено или больше не должно на него ссылаться.</summary>
    public void Release(object field)
    {
        if (ReferenceEquals(owner, field))
        {
            owner = null;
            SetInputName(null);
        }
    }

    private void SetInputName(string? inputName)
    {
        if (InputName != inputName)
        {
            InputName = inputName;
            Changed?.Invoke();
        }
    }
}
