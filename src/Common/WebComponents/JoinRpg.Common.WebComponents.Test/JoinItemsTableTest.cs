using Microsoft.AspNetCore.Components;

namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// <see cref="JoinItemsTable{TItem}"/> строит строки из <see cref="JoinItemsTable{TItem}.Items"/>
/// по шаблону <see cref="JoinItemsTable{TItem}.ItemTemplate"/>, разметку и стили наследует от
/// <see cref="JoinTable"/>. Строка-заглушка <see cref="JoinItemsTable{TItem}.EmptyContent"/>
/// показывается, только когда элементов нет.
/// </summary>
public class JoinItemsTableTest
{
    // Текст прямо в <tr> без <td> HTML-парсер выносит за пределы таблицы — поэтому ячейка.
    private static readonly RenderFragment<string> Row = item => builder =>
    {
        builder.OpenElement(0, "tr");
        builder.AddAttribute(1, "class", "item");
        builder.OpenElement(2, "td");
        builder.AddContent(3, item);
        builder.CloseElement();
        builder.CloseElement();
    };

    private static readonly RenderFragment Empty = builder =>
    {
        builder.OpenElement(0, "tr");
        builder.AddAttribute(1, "class", "empty");
        builder.OpenElement(2, "td");
        builder.AddContent(3, "(пусто)");
        builder.CloseElement();
        builder.CloseElement();
    };

    [Fact]
    public void WithItems_RendersRows()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinItemsTable<string>>(p => p
            .Add(x => x.Items, ["101", "102"])
            .Add(x => x.ItemTemplate, Row)
            .Add(x => x.Bordered, true)
            .Add(x => x.Hover, true));

        cut.FindAll("tbody tr.item").Count.ShouldBe(2);
        var table = cut.Find("table");
        table.ClassList.ShouldContain("join-table");
        table.ClassList.ShouldContain("join-table--bordered");
        table.ClassList.ShouldContain("join-table--hover");
    }

    [Fact]
    public void NoItems_ShowsEmptyContent()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinItemsTable<string>>(p => p
            .Add(x => x.Items, [])
            .Add(x => x.ItemTemplate, Row)
            .Add(x => x.EmptyContent, Empty));

        cut.Find("tbody tr.empty").TextContent.ShouldBe("(пусто)");
    }

    [Fact]
    public void WithItems_HidesEmptyContent()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinItemsTable<string>>(p => p
            .Add(x => x.Items, ["101", "102"])
            .Add(x => x.ItemTemplate, Row)
            .Add(x => x.EmptyContent, Empty));

        cut.FindAll("tbody tr.item").Count.ShouldBe(2);
        cut.FindAll("tbody tr.empty").ShouldBeEmpty();
    }

    [Fact]
    public void NoItemsWithoutEmptyContent_RendersEmptyBody()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinItemsTable<string>>(p => p
            .Add(x => x.Items, [])
            .Add(x => x.ItemTemplate, Row));

        cut.FindAll("tbody tr").ShouldBeEmpty();
    }

    [Fact]
    public void ParentRerender_BuildsBodyFromNewItems_WithoutWritingTableBody()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinItemsTable<string>>(p => p
            .Add(x => x.Items, ["101"])
            .Add(x => x.ItemTemplate, Row));

        cut.Render(p => p
            .Add(x => x.Items, ["201", "202"])
            .Add(x => x.ItemTemplate, Row));

        cut.FindAll("tbody tr.item").Select(row => row.TextContent).ShouldBe(["201", "202"]);
        cut.Instance.TableBody.ShouldBeNull();
    }

    [Fact]
    public void TableBodySet_Throws()
    {
        using var ctx = new BunitContext();

        Should.Throw<InvalidOperationException>(() => ctx.Render<JoinItemsTable<string>>(p => p
            .Add(x => x.Items, ["101"])
            .Add(x => x.ItemTemplate, Row)
            .Add(x => x.TableBody, "<tr><td>вручную</td></tr>")));
    }

    [Fact]
    public void RendersWithBaseScopeAttribute()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinItemsTable<string>>(p => p
            .Add(x => x.Items, ["101"])
            .Add(x => x.ItemTemplate, Row));

        // Стили таблицы живут в JoinTable.razor.css, поэтому разметка несёт scope-атрибут базы.
        cut.Find("table").Attributes.ShouldContain(a => a.Name.StartsWith("b-", StringComparison.Ordinal));
    }
}
