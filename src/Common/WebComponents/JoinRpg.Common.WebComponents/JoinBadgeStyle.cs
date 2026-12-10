namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Классы собственных стилей <see cref="JoinBadge"/> (см. JoinBadge.razor.css). Классов Bootstrap здесь нет намеренно.
/// </summary>
internal static class JoinBadgeStyle
{
    public static string Build(VariationStyleEnum? variationStyle, SizeStyleEnum? size)
    {
        var variationString = variationStyle switch
        {
            VariationStyleEnum.None or null => " join-badge--default",
            VariationStyleEnum.Primary => " join-badge--primary",
            VariationStyleEnum.Success => " join-badge--success",
            VariationStyleEnum.Info => " join-badge--info",
            VariationStyleEnum.Warning => " join-badge--warning",
            VariationStyleEnum.Danger => " join-badge--danger",
            _ => throw new ArgumentException("Incorrect variation", nameof(variationStyle)),
        };

        var sizeString = size switch
        {
            SizeStyleEnum.Medium or null => "",
            SizeStyleEnum.Large => " join-badge--lg",
            SizeStyleEnum.Small => " join-badge--sm",
            SizeStyleEnum.ExtraSmall => " join-badge--xs",
            _ => throw new ArgumentException("Incorrect size", nameof(size)),
        };

        return "join-badge" + variationString + sizeString;
    }
}
