using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Таблица, которая строит строки из списка <typeparamref name="TItem"/> по шаблону
/// <see cref="ItemTemplate"/>. Разметка и стили наследуются от <see cref="JoinTable"/>;
/// унаследованный параметр <see cref="JoinTable.TableBody"/> не используется и запрещён —
/// тело таблицы всегда строится из <see cref="Items"/>.
/// </summary>
[RenderCategory(RenderCategory.Static)]
public class JoinItemsTable<TItem> : JoinTable
{
    private RenderFragment? _itemsBody;

    /// <summary>
    /// Элементы, по которым строятся строки таблицы.
    /// </summary>
    [Parameter, EditorRequired]
    public IReadOnlyList<TItem> Items { get; set; } = default!;

    /// <summary>
    /// Шаблон одной строки таблицы (<c>&lt;tr&gt;</c>) для элемента.
    /// </summary>
    [Parameter, EditorRequired]
    public RenderFragment<TItem> ItemTemplate { get; set; } = default!;

    /// <summary>
    /// Что показать в теле таблицы, когда строк нет — обычно строку-заглушку
    /// (<c>&lt;tr&gt;&lt;td colspan="…"&gt;…&lt;/td&gt;&lt;/tr&gt;</c>).
    /// </summary>
    [Parameter]
    public RenderFragment? EmptyContent { get; set; }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (TableBody is not null && !ReferenceEquals(TableBody, _itemsBody))
        {
            throw new InvalidOperationException(
                "JoinItemsTable строит тело таблицы из Items — параметр TableBody задавать нельзя.");
        }
        _itemsBody ??= RenderItems;
        TableBody = _itemsBody;
        base.OnParametersSet();
    }

    private void RenderItems(RenderTreeBuilder builder)
    {
        if (Items.Count == 0 && EmptyContent is not null)
        {
            builder.AddContent(0, EmptyContent);
            return;
        }
        foreach (var item in Items)
        {
            builder.AddContent(1, ItemTemplate(item));
        }
    }
}
