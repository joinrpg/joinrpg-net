namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Цветовой вариант компонента. <see cref="None"/> — вид по умолчанию, модификатора у него нет.
/// </summary>
public enum VariationStyleEnum
{
    /// <summary>
    /// Вид по умолчанию: модификатора нет.
    /// </summary>
    None,

    /// <summary>
    /// Успех (модификатор <c>--success</c>).
    /// </summary>
    Success,

    /// <summary>
    /// Предупреждение (модификатор <c>--warning</c>).
    /// </summary>
    Warning,

    /// <summary>
    /// Опасность или ошибка (модификатор <c>--danger</c>).
    /// </summary>
    Danger,

    /// <summary>
    /// Информация (модификатор <c>--info</c>).
    /// </summary>
    Info,

    /// <summary>
    /// Основной (модификатор <c>--primary</c>).
    /// </summary>
    Primary,
}
