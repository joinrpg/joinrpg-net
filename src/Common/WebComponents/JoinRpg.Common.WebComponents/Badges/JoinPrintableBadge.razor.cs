using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Бейдж для печати: прямоугольник заданного размера в миллиметрах, фоновая картинка и строки по центру.
/// </summary>
/// <remarks>
/// <para>
/// Размер шрифта каждой строки подбирает скрипт <c>wwwroot/printable-badge.js</c>: от
/// <see cref="PrintableBadgeLine.MaxFontPt"/> вниз, пока строка не влезет в ширину, но не меньше
/// <see cref="PrintableBadgeLine.MinFontPt"/>. Если и на минимальном не влезает — строка переносится
/// (не больше двух строк). Без скрипта строка печатается максимальным шрифтом.
/// </para>
/// <para>
/// Скрипт нужен только страницам с бейджами. Интерактивный бейдж (превью в редакторе) подключает его сам
/// и перегоняет шрифт после каждой отрисовки; статическая страница печати подключает его тегом.
/// </para>
/// <para>Фон — <c>&lt;img&gt;</c>, а не <c>background-image</c>: фоновые картинки браузер по умолчанию не печатает.</para>
/// <para>Режим: гибридный.</para>
/// </remarks>
[RenderCategory(RenderCategory.Hybrid)]
public partial class JoinPrintableBadge : IAsyncDisposable
{
    // Путь к скрипту подгонки шрифта относительно базового адреса сайта.
    private const string ModulePath = "_content/JoinRpg.Common.WebComponents/printable-badge.js";

    [Inject]
    private IJSRuntime JS { get; set; } = null!;

    [Inject]
    private NavigationManager Navigation { get; set; } = null!;

    /// <summary>Ширина бейджа, мм</summary>
    [Parameter, EditorRequired]
    public int WidthMm { get; set; }

    /// <summary>Высота бейджа, мм</summary>
    [Parameter, EditorRequired]
    public int HeightMm { get; set; }

    /// <summary>Ссылка на фоновую картинку; растягивается на весь бейдж с сохранением пропорций (обрезается)</summary>
    [Parameter]
    public string? BackgroundUrl { get; set; }

    /// <summary>Строки бейджа с уже вычисленным текстом и раскладкой; выводятся в заданном порядке</summary>
    [Parameter, EditorRequired]
    public IReadOnlyList<PrintableBadgeLine> Lines { get; set; } = null!;

    /// <summary>
    /// Прочие HTML-атрибуты (<c>id</c>, <c>data-*</c>…). Выводятся на корневой элемент бейджа.
    /// Переданные <c>class</c> и <c>style</c> дописываются к собственным классу и размерам бейджа.
    /// </summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    private ElementReference badge;
    private Task<IJSObjectReference>? moduleTask;

    private IEnumerable<KeyValuePair<string, object>>? OtherAttributes
        => AdditionalAttributes?.Where(attribute => !IsMerged(attribute.Key));

    private string RootClass => Merge("join-printable-badge", "class", " ");

    // Свой размер идёт первым: style потребителя дополняет его, а не затирает.
    private string RootStyle => Merge($"width: {WidthMm}mm; height: {HeightMm}mm", "style", "; ");

    private string Merge(string own, string attributeName, string separator)
    {
        var extra = AdditionalAttributes?
            .FirstOrDefault(attribute => string.Equals(attribute.Key, attributeName, StringComparison.OrdinalIgnoreCase))
            .Value?.ToString();
        return string.IsNullOrWhiteSpace(extra) ? own : own + separator + extra;
    }

    private static bool IsMerged(string name)
        => string.Equals(name, "class", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "style", StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // В статическом рендере (страница печати) JS-interop недоступен — там модуль подключён тегом.
        if (!RendererInfo.IsInteractive)
        {
            return;
        }

        try
        {
            // Адрес — от базового адреса сайта (<base href>), а не от корня домена (#5974).
            moduleTask ??= JS.InvokeAsync<IJSObjectReference>("import", Navigation.BaseUri + ModulePath).AsTask();
            var module = await moduleTask;
            await module.InvokeVoidAsync("fitBadges", badge);
        }
        catch (JSDisconnectedException)
        {
            // Circuit уже закрыт — подгонять шрифт нечего.
        }
    }

    /// <summary>Освобождает импортированный модуль скрипта подгонки шрифта</summary>
    public async ValueTask DisposeAsync()
    {
        if (moduleTask is not null)
        {
            try
            {
                await (await moduleTask).DisposeAsync();
            }
            catch (JSDisconnectedException)
            {
                // Circuit уже закрыт — освобождать нечего.
            }
        }
    }
}
