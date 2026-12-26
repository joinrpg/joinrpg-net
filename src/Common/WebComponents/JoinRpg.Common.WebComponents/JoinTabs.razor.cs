using Microsoft.AspNetCore.Components;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Вкладки: внутри лежат <see cref="JoinTab"/>, видна одна. Содержимое вкладки не создаётся, пока её
/// не открыли в первый раз, а потом только скрывается — введённое и загруженное в ней сохраняется.
/// Открытая вкладка пишется в якорь адреса (<see cref="JoinTab.Id"/>): на неё можно дать ссылку, и она
/// остаётся открытой после обновления страницы.
/// <para>
/// Режим: гибридный. В интерактивном острове вкладки переключает Blazor. На статической странице —
/// JoinRpg.Common.WebComponents.lib.module.js: сервер рендерит все доступные вкладки, но неоткрытые кладёт в
/// <c>&lt;template&gt;</c>, где браузер не грузит картинки и не выполняет скрипты. Blazor-остров внутри
/// вкладки статической страницы не запустится — делайте островом весь набор вкладок.
/// </para>
/// <para>
/// Поля неоткрытой вкладки не входят в форму: форму держите целиком внутри одной вкладки, а не вокруг набора.
/// Вкладки идут в порядке появления: добавленная позже (<c>@if</c> после загрузки данных) встанет в конец.
/// Якорь на вкладку вложенного набора работает, только когда внешняя вкладка уже открыта.
/// </para>
/// </summary>
public partial class JoinTabs
{
    private readonly List<JoinTab> tabs = [];
    // Вкладка из якоря или нажатая, которую ещё не открыли: из якоря могла пока не появиться.
    private string? requestedTabId;

    [Inject] private NavigationManager NavigationManager { get; set; } = null!;

    /// <summary>Вкладки — <see cref="JoinTab"/>.</summary>
    [Parameter, EditorRequired] public RenderFragment ChildContent { get; set; } = null!;

    /// <summary>Название набора вкладок для экранного диктора.</summary>
    [Parameter, EditorRequired] public string Label { get; set; } = null!;

    /// <summary>
    /// <see cref="JoinTab.Id"/> вкладки, открытой при первой отрисовке; <c>null</c> — первая доступная.
    /// Якорь в адресе важнее.
    /// </summary>
    [Parameter] public string? DefaultTabId { get; set; }

    /// <summary>Атрибуты, выводимые на корневой элемент; <c>class</c> дописывается к собственному.</summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    /// <summary>Открытая вкладка; <c>null</c>, пока вкладки не зарегистрировались.</summary>
    internal string? ActiveTabId { get; private set; }

    /// <summary>Blazor в браузере не заработает: вкладки переключает скрипт пакета.</summary>
    internal bool IsStaticPage => !RendererInfo.IsInteractive && AssignedRenderMode is null;

    /// <summary>Остров ещё не ожил: нажатие потерялось бы, поэтому кнопки неактивны.</summary>
    private bool IsPrerenderedIsland => !RendererInfo.IsInteractive && AssignedRenderMode is not null;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        // На сервере якоря в адресе нет: статической странице его применяет скрипт.
        var fragment = new Uri(NavigationManager.Uri).Fragment;
        requestedTabId = fragment.Length > 1 ? Uri.UnescapeDataString(fragment[1..]) : null;
    }

    internal void Register(JoinTab tab)
    {
        tabs.Add(tab);
        StateHasChanged();
    }

    internal void Unregister(JoinTab tab)
    {
        _ = tabs.Remove(tab);
        StateHasChanged();
    }

    internal void TabChanged() => StateHasChanged();

    private void Activate(JoinTab tab) => requestedTabId = tab.Id;

    /// <summary>
    /// Выбирает открытую вкладку в начале отрисовки, когда известны все вкладки: реши это каждая вкладка
    /// сама при регистрации, первая успела бы загрузить содержимое, хотя открыть надо другую.
    /// </summary>
    private void ResolveActiveTab()
    {
        var active = FindEnabled(requestedTabId) ?? FindEnabled(ActiveTabId) ?? FindEnabled(DefaultTabId) ?? tabs.Find(tab => !tab.Disabled);
        // Недоступную вкладку тоже больше не ждём: иначе набор переключился бы сам, когда она станет доступной.
        if (tabs.Exists(tab => tab.Id == requestedTabId))
        {
            requestedTabId = null;
        }
        if (active?.Id == ActiveTabId)
        {
            return;
        }

        ActiveTabId = active?.Id;
        foreach (var tab in tabs)
        {
            tab.Refresh();
        }
    }

    private JoinTab? FindEnabled(string? id) => id is null ? null : tabs.Find(tab => tab.Id == id && !tab.Disabled);
}
