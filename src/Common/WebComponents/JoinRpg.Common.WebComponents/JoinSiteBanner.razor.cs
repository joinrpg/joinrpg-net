using Microsoft.AspNetCore.Components;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Глобальное объявление над содержимым страницы. В отличие от <see cref="JoinAlert"/>, занимает место
/// над шапкой содержимого и умеет закрываться насовсем: закрытие запоминает сервер.
/// </summary>
/// <remarks>Режим: статический.</remarks>
[RenderCategory(RenderCategory.Static)]
public partial class JoinSiteBanner
{
    /// <summary>
    /// Содержимое объявления. Не задано — ничего не выводится.
    /// </summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Адрес, на который крестик отправляет POST: сервер запоминает, что баннер закрыт, и больше его не выводит.
    /// Ответом должен быть переход на прежнюю страницу — его увидит пользователь без JS. Не задан — крестика нет.
    /// </summary>
    [Parameter] public string? DismissAction { get; set; }

    /// <summary>
    /// Подпись крестика для экранного диктора.
    /// </summary>
    [Parameter] public string DismissLabel { get; set; } = "Закрыть объявление";

    /// <summary>
    /// Прочие HTML-атрибуты (<c>id</c>, <c>data-*</c>, <c>aria-*</c>…) — выводятся на корневой элемент.
    /// Переданный <c>class</c> дописывается к собственному классу компонента.
    /// </summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    private IEnumerable<KeyValuePair<string, object>>? OtherAttributes
        => AdditionalAttributes?.Where(attribute => !IsClass(attribute.Key));

    private string RootClass
    {
        get
        {
            var extra = AdditionalAttributes?.FirstOrDefault(attribute => IsClass(attribute.Key)).Value?.ToString();
            return string.IsNullOrWhiteSpace(extra) ? "join-site-banner" : $"join-site-banner {extra}";
        }
    }

    private static bool IsClass(string name) => string.Equals(name, "class", StringComparison.OrdinalIgnoreCase);
}
