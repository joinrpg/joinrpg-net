namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Размер компонента. <see cref="Medium"/> — размер оформления по умолчанию, модификатора у него нет.
/// </summary>
public enum SizeStyleEnum
{
    /// <summary>
    /// Большой (модификатор <c>--lg</c>).
    /// </summary>
    Large,

    /// <summary>
    /// Средний, размер по умолчанию: модификатора нет.
    /// </summary>
    Medium,

    /// <summary>
    /// Малый (модификатор <c>--sm</c>).
    /// </summary>
    Small,

    /// <summary>
    /// Очень малый (модификатор <c>--xs</c>).
    /// </summary>
    ExtraSmall,
}
