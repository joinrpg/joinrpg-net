namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Категория компонента по режиму рендеринга — где он работает: на статической странице, в острове
/// до загрузки WebAssembly, только в интерактивном режиме. См. стандарт 19 (STANDARDS.md пакета).
/// Объявляется атрибутом <see cref="RenderCategoryAttribute"/> на классе компонента.
/// </summary>
public enum RenderCategory
{
    /// <summary>
    /// Работает полностью без Blazor-рантайма: ссылки, постинг формы, <c>&lt;details&gt;</c>,
    /// делегированный JS пакета. В интерактивном острове — так же.
    /// </summary>
    Static = 0,

    /// <summary>
    /// Без Blazor-рантайма работает нативно (поле постится формой, поведение — делегированным JS),
    /// в интерактивном острове поверх добавляется поведение Blazor (привязка, <c>EditContext</c>).
    /// Компонент, который без интерактивности работает только при определённом параметре
    /// (<c>JoinEditForm Static</c>), тоже гибридный — условие описано в его документации.
    /// </summary>
    Hybrid = 1,

    /// <summary>
    /// Без Blazor-рантайма не работает и на статической странице не используется. До загрузки
    /// WebAssembly сам неактивен (по <c>RendererInfo.IsInteractive</c>) или заблокирован <c>&lt;fieldset disabled&gt;</c>
    /// формы <see cref="JoinEditForm"/>.
    /// </summary>
    Interactive = 2,
}

/// <summary>
/// Объявляет категорию компонента по режиму рендеринга (стандарт 19). В <c>.razor</c> —
/// <c>@attribute [RenderCategory(RenderCategory.Static)]</c>. Не наследуется: наследник объявляет
/// категорию сам.
/// </summary>
/// <param name="category">Категория компонента.</param>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class RenderCategoryAttribute(RenderCategory category) : Attribute
{
    /// <summary>
    /// Категория компонента.
    /// </summary>
    public RenderCategory Category { get; } = category;
}
