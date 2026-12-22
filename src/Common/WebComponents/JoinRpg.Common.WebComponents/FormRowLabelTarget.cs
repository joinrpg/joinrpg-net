namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Связь подписи <see cref="JoinFormRow"/> с полем ввода внутри строки. Строка каскадирует этот объект вниз,
/// поле забирает у него id (<see cref="Claim"/>), и подпись получает <c>&lt;label for&gt;</c> на это поле.
/// Пока ни одно поле id не забрало, у подписи нет <c>for</c> — она не ссылается на несуществующий элемент.
/// </summary>
public sealed class FormRowLabelTarget
{
    private readonly string generatedId;
    private readonly Action onClaimed;
    private object? owner;

    internal FormRowLabelTarget(string? fieldName, Action onClaimed)
    {
        // Guid, а не счётчик: статические строки нумерует сервер, острова — WASM, и на одной странице
        // счётчики могли совпасть — тогда подпись ссылалась бы на чужое поле.
        generatedId = $"formrow-{fieldName ?? "field"}-{Guid.NewGuid():N}";
        this.onClaimed = onClaimed;
    }

    /// <summary>
    /// id самой подписи. Нужен полям, которые не являются labelable-элементом (у <see cref="JoinTypedSelector{TKey, TItem}"/>
    /// кнопка — <c>&lt;summary&gt;</c>): <c>&lt;label for&gt;</c> им имя не даёт, и они ссылаются на подпись через <c>aria-labelledby</c>.
    /// </summary>
    public string LabelId => $"{generatedId}-label";

    /// <summary>id поля, на которое ссылается подпись. <c>null</c> — ни одно поле его не забрало.</summary>
    public string? InputId { get; private set; }

    /// <summary>
    /// Забрать id для поля. Подпись ссылается на первое забравшее поле; остальным полям строки возвращается
    /// <c>null</c> — иначе в строке оказались бы два элемента с одним id.
    /// </summary>
    /// <param name="field">Компонент поля: повторный вызов от него же при перерисовке возвращает тот же id.</param>
    /// <param name="explicitId">Явный <c>id</c> поля, если он задан в разметке: подпись сошлётся на него.</param>
    /// <returns>id, который поле должно вывести, или <paramref name="explicitId"/>, если строка уже занята другим полем.</returns>
    public string? Claim(object field, string? explicitId = null)
    {
        if (owner is not null && !ReferenceEquals(owner, field))
        {
            return explicitId;
        }

        owner = field;
        var id = explicitId ?? generatedId;
        if (InputId != id)
        {
            InputId = id;
            // Подпись выведена раньше поля — строку надо перерисовать, чтобы у неё появился for.
            onClaimed();
        }
        return id;
    }

    /// <summary>Выведена ли подпись: у строки без подписи элемента с <see cref="LabelId"/> нет.</summary>
    internal bool HasLabel { get; set; }

    /// <summary>
    /// Забрать подпись для составного поля без одного контрола (группы радиокнопок): <c>&lt;label for&gt;</c>
    /// указал бы только на одну радиокнопку, поэтому поле ссылается на подпись через <c>aria-labelledby</c>,
    /// а у подписи <c>for</c> не появляется.
    /// </summary>
    /// <param name="field">Компонент поля: повторный вызов от него же при перерисовке возвращает тот же id.</param>
    /// <returns>
    /// <see cref="LabelId"/> для <c>aria-labelledby</c>; <c>null</c>, если подпись уже забрало другое поле строки
    /// или подписи у строки нет.
    /// </returns>
    internal string? ClaimLabelledBy(object field)
    {
        if (owner is not null && !ReferenceEquals(owner, field))
        {
            return null;
        }

        owner = field;
        return HasLabel ? LabelId : null;
    }

    /// <summary>Достать явный <c>id</c> из атрибутов, собранных через <c>CaptureUnmatchedValues</c>.</summary>
    public static string? ExplicitId(IReadOnlyDictionary<string, object>? attributes)
        => attributes?.TryGetValue("id", out var id) == true ? id?.ToString() : null;
}
