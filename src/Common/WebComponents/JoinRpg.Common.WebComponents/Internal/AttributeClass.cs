namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Класс элемента с прочими атрибутами (стандарт 7): переданный в <c>AdditionalAttributes</c> <c>class</c>
/// дописывается к собственным классам компонента, а не заменяет их. В разметке атрибут <c>class</c>
/// с этим значением ставится после <c>@attributes</c>, чтобы перебить переданный.
/// </summary>
internal static class AttributeClass
{
    public static string Merge(string ownClass, IReadOnlyDictionary<string, object>? attributes)
        => attributes?.TryGetValue("class", out var extra) == true && extra?.ToString() is { Length: > 0 } extraClass
            ? $"{ownClass} {extraClass}"
            : ownClass;
}
