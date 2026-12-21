using Bunit;
using JoinRpg.Web.Finances.Expenses;
using Shouldly;
using Xunit;

namespace JoinRpg.Web.Finances.Test;

public class ExpenseSummaryTableTest : BunitContext
{
    [Fact]
    public void RendersRowsAndTotals()
    {
        var cut = Render<ExpenseSummaryTable>(p => p
            .Add(x => x.Rows,
            [
                new ExpenseSummaryRowViewModel("Аренда базы\\Жилые корпуса", ApprovedPlannedCost: 3000, ApprovedActualCost: 2800, ProposedCost: 500),
                new ExpenseSummaryRowViewModel("Расходники", ApprovedPlannedCost: 1000, ApprovedActualCost: 0, ProposedCost: 0),
                new ExpenseSummaryRowViewModel("Итого", ApprovedPlannedCost: 4000, ApprovedActualCost: 2800, ProposedCost: 500, IsTotal: true),
            ]));

        cut.Markup.ShouldContain("Аренда базы\\Жилые корпуса");
        cut.Markup.ShouldContain("План (одобрено)");
        cut.Markup.ShouldContain("Факт (одобрено)");
        cut.Markup.ShouldContain("На рассмотрении");

        // Цены по порядку: строки (план/факт/на рассмотрении), потом строка «Итого».
        cut.FindAll(".join-price").Select(e => e.TextContent).ToArray()
            .ShouldBe(["3000 ₽", "2800 ₽", "500 ₽", "1000 ₽", "0 ₽", "0 ₽", "4000 ₽", "2800 ₽", "500 ₽"]);

        // Денежные колонки выравнены по правому краю.
        cut.FindAll("th.text-right").Count.ShouldBe(3);
        cut.FindAll("td.text-right").Count.ShouldBe(9);

        // Строка «Итого» выделена классом, жирность задаётся стилем для ячеек.
        var totalRow = cut.FindAll("tr").Single(tr => tr.TextContent.Contains("Итого"));
        totalRow.ClassList.ShouldContain("total");
        totalRow.QuerySelectorAll("b").ShouldBeEmpty();
    }

    [Fact]
    public void RendersKopecksWhenPresent()
    {
        var cut = Render<ExpenseSummaryTable>(p => p
            .Add(x => x.Rows,
            [
                new ExpenseSummaryRowViewModel("Расходники", ApprovedPlannedCost: 49.90m, ApprovedActualCost: 149.70m, ProposedCost: 0),
            ]));

        // Копейки показываются только если есть
        cut.FindAll(".join-price").Select(e => e.TextContent).ToArray()
            .ShouldBe(["49,9 ₽", "149,7 ₽", "0 ₽"]);
    }

    [Fact]
    public void EmptyRowsShowPlaceholder()
    {
        var cut = Render<ExpenseSummaryTable>(p => p.Add(x => x.Rows, []));

        cut.Markup.ShouldContain("Расходов пока нет");
    }
}
