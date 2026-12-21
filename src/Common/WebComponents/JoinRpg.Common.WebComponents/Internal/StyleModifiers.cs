namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Перевод общих <see cref="VariationStyleEnum"/> и <see cref="SizeStyleEnum"/> в BEM-модификаторы
/// блока компонента (стандарт 11 в STANDARDS.md): одна функция пакета вместо switch в каждом компоненте.
/// </summary>
/// <remarks>
/// Вид и размер по умолчанию (<c>null</c>, <see cref="VariationStyleEnum.None"/>,
/// <see cref="SizeStyleEnum.Medium"/>) модификатора не дают: их оформление — у самого блока.
/// </remarks>
internal static class StyleModifiers
{
    /// <summary>
    /// Корневой класс блока с модификаторами варианта и размера:
    /// <c>join-button join-button--danger join-button--sm</c>.
    /// </summary>
    /// <param name="block">BEM-блок компонента, например <c>join-badge</c>.</param>
    /// <param name="variation">Цветовой вариант.</param>
    /// <param name="size">Собственный размер компонента.</param>
    /// <param name="groupSize">Каскадный размер группы — берётся, если <paramref name="size"/> не задан.</param>
    public static string Build(
        string block,
        VariationStyleEnum? variation = null,
        SizeStyleEnum? size = null,
        SizeStyleEnum? groupSize = null)
    {
        var result = block;
        if (Variation(block, variation) is { } variationModifier)
        {
            result += " " + variationModifier;
        }
        if (Size(block, size ?? groupSize) is { } sizeModifier)
        {
            result += " " + sizeModifier;
        }
        return result;
    }

    /// <summary>
    /// Модификатор варианта (<c>join-badge--danger</c>) или <c>null</c> для вида по умолчанию.
    /// </summary>
    public static string? Variation(string block, VariationStyleEnum? variation) => variation switch
    {
        null or VariationStyleEnum.None => null,
        VariationStyleEnum.Primary => block + "--primary",
        VariationStyleEnum.Success => block + "--success",
        VariationStyleEnum.Info => block + "--info",
        VariationStyleEnum.Warning => block + "--warning",
        VariationStyleEnum.Danger => block + "--danger",
        _ => throw new ArgumentOutOfRangeException(nameof(variation), variation, "Некорректный вариант"),
    };

    /// <summary>
    /// Модификатор размера (<c>join-badge--sm</c>) или <c>null</c> для размера по умолчанию.
    /// </summary>
    public static string? Size(string block, SizeStyleEnum? size) => size switch
    {
        null or SizeStyleEnum.Medium => null,
        SizeStyleEnum.Large => block + "--lg",
        SizeStyleEnum.Small => block + "--sm",
        SizeStyleEnum.ExtraSmall => block + "--xs",
        _ => throw new ArgumentOutOfRangeException(nameof(size), size, "Некорректный размер"),
    };
}
