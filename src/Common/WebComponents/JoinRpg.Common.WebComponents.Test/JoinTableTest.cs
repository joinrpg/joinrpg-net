namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// <see cref="JoinTable"/> оформляется собственными стилями (JoinTable.razor.css) вместо классов
/// Bootstrap 3 (table, table-bordered, table-hover, table-responsive). Тест проверяет разметку:
/// классы таблицы и модификаторов, прокручиваемую обёртку и обёртку ячеек заголовка в tr.
/// </summary>
public class JoinTableTest
{
    [Fact]
    public void Default_RendersJoinTableClasses_InsideResponsiveWrapper()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<JoinTable>();

        var table = cut.Find(".join-table__scroll > table.join-table");
        table.ClassList.ShouldNotContain("table");
        table.ClassList.ShouldNotContain("table-bordered");
        table.ClassList.ShouldNotContain("table-hover");
    }

    [Fact]
    public void ResponsiveOff_NoWrapper()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<JoinTable>(p => p.Add(x => x.Responsive, false));

        cut.FindAll(".join-table__scroll").ShouldBeEmpty();
        cut.Find("table.join-table").ShouldNotBeNull();
    }

    [Fact]
    public void BorderedHover_AddModifierClasses()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<JoinTable>(p => p
            .Add(x => x.Bordered, true)
            .Add(x => x.Hover, true));

        var table = cut.Find("table");
        table.ClassList.ShouldContain("join-table");
        table.ClassList.ShouldContain("join-table--bordered");
        table.ClassList.ShouldContain("join-table--hover");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AdditionalAttributes_OnTable_ClassAppended(bool responsive)
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<JoinTable>(p => p
            .Add(x => x.Responsive, responsive)
            .Add(x => x.Bordered, true)
            .AddUnmatched("id", "games")
            .AddUnmatched("data-kind", "list")
            .AddUnmatched("class", "extra"));

        var table = cut.Find("table");
        table.Id.ShouldBe("games");
        table.GetAttribute("data-kind").ShouldBe("list");
        table.ClassList.ShouldContain("join-table");
        table.ClassList.ShouldContain("join-table--bordered");
        table.ClassList.ShouldContain("extra");
        cut.FindAll("div.join-table__scroll[id], div.join-table__scroll.extra").ShouldBeEmpty();
    }

    [Fact]
    public void Header_WrappedInTr()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<JoinTable>(p => p
            .Add(x => x.TableHeader, "<th>Имя</th>"));

        cut.Find("thead tr th").TextContent.ShouldBe("Имя");
    }

    [Fact]
    public void Body_RendersFragment()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<JoinTable>(p => p
            .Add(x => x.TableBody, "<tr><td>Гость</td></tr>"));

        cut.Find("tbody tr td").TextContent.ShouldBe("Гость");
    }
}
