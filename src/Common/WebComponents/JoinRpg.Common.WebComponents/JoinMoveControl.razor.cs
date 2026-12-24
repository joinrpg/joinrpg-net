using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Кнопки перестановки элемента упорядоченного списка: «вверх», «вниз» и «в любую позицию» (диалог с выбором
/// элемента, после которого поставить). Ставится в строку каждого элемента; порядок хранит сервер — контрол
/// вызывает <see cref="IMoveClient"/> и отдаёт полученный порядок через <see cref="ItemsChanged"/>.
/// </summary>
/// <remarks>
/// <para>Режим: интерактивный. До загрузки WebAssembly кнопки неактивны.</para>
/// <para>
/// В отличие от <see cref="JoinItemListPanel{TItem}"/>, который только раскладывает строки списка, этот контрол
/// меняет порядок элементов — сам по себе списка не выводит.
/// </para>
/// <para>
/// Переданный <see cref="Items"/> не изменяется: новый порядок приходит в <see cref="ItemsChanged"/>, и его
/// применяет потребитель. На MVC-странице, где списка в острове нет, вместо этого включают <see cref="AutoRefresh"/>.
/// </para>
/// </remarks>
/// <typeparam name="TItem">Элемент списка.</typeparam>
[RenderCategory(RenderCategory.Interactive)]
public partial class JoinMoveControl<TItem> where TItem : class, IMoveableListItem
{
    [Inject]
    private IMoveClient MoveClient { get; set; } = null!;

    [Inject]
    private NavigationManager NavigationManager { get; set; } = null!;

    [Inject]
    private ILogger<JoinMoveControl<TItem>> Logger { get; set; } = null!;

    /// <summary>
    /// Все элементы списка, в котором переставляется <see cref="Self"/>, в текущем порядке. Контрол его не изменяет.
    /// </summary>
    [Parameter, EditorRequired]
    public IReadOnlyList<TItem> Items { get; set; } = null!;

    /// <summary>Элемент, который переставляет этот контрол; должен быть в <see cref="Items"/> (сравнение по <see cref="IMoveableListItem.Id"/>).</summary>
    [Parameter, EditorRequired]
    public TItem Self { get; set; } = null!;

    /// <summary>
    /// Вызывается после успешного перемещения с новым порядком всех элементов <see cref="Items"/> — новый список,
    /// переданный не изменяется. Порядок — как вернул сервер; элементы, которых нет в ответе сервера, идут в конце
    /// в прежнем порядке. При ошибке не вызывается: контрол сам показывает её в диалоге.
    /// </summary>
    [Parameter]
    public EventCallback<IReadOnlyList<TItem>> ItemsChanged { get; set; }

    /// <summary>
    /// Не оборачивать кнопки в собственную <see cref="JoinButtonGroup"/>: контрол стоит внутри группы потребителя
    /// рядом с другими кнопками.
    /// </summary>
    [Parameter]
    public bool SkipGroup { get; set; } = false;

    /// <summary>
    /// После успешного перемещения перезагрузить страницу. Нужно, когда список выводит не остров, а MVC-страница, и
    /// применить новый порядок из <see cref="ItemsChanged"/> некому. Перезагрузка — после вызова <see cref="ItemsChanged"/>.
    /// </summary>
    [Parameter]
    public bool AutoRefresh { get; set; } = false;

    /// <summary>
    /// Размер кнопок. Если не задан — размер группы, в которой стоят кнопки: собственной или,
    /// при <see cref="SkipGroup"/>, окружающей <see cref="JoinButtonGroup"/>; вне группы обычный.
    /// </summary>
    [Parameter]
    public SizeStyleEnum? Size { get; set; }

    private bool NotInteractive => !RendererInfo.IsInteractive;

    private bool showUp, showDown, showSort;
    private TItem? targetIfUp, targetIfDown;
    private TItem[] selectorItems = [];
    private string? _selectedTarget;
    private bool _sortDialogOpen;
    /// <summary>Диалог сортировки отрисован — можно открывать (см. <see cref="OnAfterRender"/>).</summary>
    private TaskCompletionSource? _sortDialogRendered;
    private JoinDialog? _sortDialog;
    /// <summary>
    /// Связь подписи «Поместить после» с полем выбора. Новая на каждое открытие диалога: поле в диалоге каждый раз
    /// новое, а <see cref="FormRowLabelTarget"/> отдаёт id только первому забравшему его полю.
    /// </summary>
    private FormRowLabelTarget _targetLabel = null!;
    private JoinMessageDialog? _errorDialog;
    private string? _error;
    private bool _showErrorPending;

    private static readonly IReadOnlyCollection<DialogButton> SortDialogButtons =
    [
        new DialogButton(ButtonPreset.Sort),
        new DialogButton(ButtonPreset.Cancel, cancel: true),
    ];

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        var selfId = Self.Id;
        var idx = -1;
        for (var i = 0; i < Items.Count; i++)
        {
            if (Items[i].Id == selfId) { idx = i; break; }
        }

        if (idx == -1)
        {
            throw new InvalidOperationException("Self не найден в Items");
        }

        showUp = idx > 0;
        showDown = idx < Items.Count - 1;
        showSort = Items.Count > 1;
        targetIfUp = idx > 1 ? Items[idx - 2] : null;
        targetIfDown = idx < Items.Count - 1 ? Items[idx + 1] : null;
        _selectedTarget = null;

        selectorItems = [.. Items.Where(i => i.Id != selfId)];
    }

    private Task MoveUpAsync(ButtonClickEventArgs args) => ExecuteMoveAsync(targetIfUp?.Id, args);

    private Task MoveDownAsync(ButtonClickEventArgs args) => ExecuteMoveAsync(targetIfDown?.Id, args);

    private async Task OpenSortDialogAsync(ButtonClickEventArgs args)
    {
        _targetLabel = new FormRowLabelTarget("move-after", StateHasChanged);
        _sortDialogOpen = true;
        _sortDialogRendered = new TaskCompletionSource();
        try
        {
            await _sortDialogRendered.Task;
            var result = await _sortDialog!.ShowModalAsync();
            _sortDialogOpen = false;
            if (result == nameof(ButtonPreset.Sort))
            {
                await ExecuteMoveAsync(_selectedTarget, args);
            }
        }
        finally
        {
            _sortDialogOpen = false;
            _sortDialogRendered = null;
        }
    }

    /// <inheritdoc />
    protected override void OnAfterRender(bool firstRender)
    {
        // Диалог сортировки появился в разметке — открыть его можно только теперь
        if (_sortDialogOpen && _sortDialog is not null)
        {
            _ = _sortDialogRendered?.TrySetResult();
        }

        // Диалог появляется в разметке только с ошибкой — открыть его можно после отрисовки
        if (_showErrorPending && _errorDialog is not null)
        {
            _showErrorPending = false;
            _ = _errorDialog.ShowModalAsync();
        }
    }

    private void ShowError(string text)
    {
        _error = text;
        _showErrorPending = true;
        StateHasChanged();
    }

    /// <summary>
    /// Переместить элемент. С <see cref="AutoRefresh"/> после успеха страница перезагружается, и кнопка
    /// остаётся в прогрессе до перезагрузки; иначе прогресс снимается сам.
    /// </summary>
    private async Task ExecuteMoveAsync(string? moveAfterIdStr, ButtonClickEventArgs args)
    {
        string[] newOrder;
        try
        {
            newOrder = await MoveClient.MoveAfterAsync(Self.Id, Self.ParentId, moveAfterIdStr);
        }
        catch (ServerProblemException exception)
        {
            // Отказ сервера (проект заблокирован, нет прав) — причину показываем как есть
            ShowError(exception.Message);
            return;
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "Ошибка при перемещении {SelfId}", Self.Id);
            ShowError("Не удалось переместить — попробуйте обновить страницу");
            return;
        }

        if (ItemsChanged.HasDelegate)
        {
            await ItemsChanged.InvokeAsync(Reorder(Items, newOrder));
        }

        if (AutoRefresh)
        {
            NavigationManager.NavigateTo(NavigationManager.Uri, forceLoad: true);
            args.ExitProgressState = false;
        }
    }

    /// <summary>
    /// Новый список из <paramref name="items"/> в порядке <paramref name="newOrder"/>. Незнакомые и повторные id
    /// из ответа пропускаются, элементы, которых в ответе нет, идут в конце в прежнем порядке — ни один элемент
    /// не теряется и не повторяется.
    /// </summary>
    internal static IReadOnlyList<TItem> Reorder(IReadOnlyList<TItem> items, IEnumerable<string> newOrder)
    {
        var rest = items.ToDictionary(i => i.Id);
        var result = new List<TItem>(items.Count);
        foreach (var id in newOrder)
        {
            if (rest.Remove(id, out var item))
            {
                result.Add(item);
            }
        }
        result.AddRange(items.Where(i => rest.ContainsKey(i.Id)));
        return result;
    }
}
