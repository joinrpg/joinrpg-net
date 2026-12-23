using Bunit;
using JoinRpg.DomainTypes.Finances;
using JoinRpg.Web.Finances.BudgetItems;
using Shouldly;
using Xunit;

namespace JoinRpg.Web.Finances.Test;

public class BudgetSummaryTableTest : BunitContext
{
    [Fact]
    public void RendersRowsAndTotals()
    {
        var cut = Render<BudgetSummaryTable>(p => p
            .Add(x => x.Kind, BudgetItemKind.Expense)
            .Add(x => x.Rows,
            [
                new BudgetSummaryRowViewModel("Аренда базы\\Жилые корпуса", ApprovedPlannedCost: 3000, ApprovedActualCost: 2800, ProposedCost: 500),
                new BudgetSummaryRowViewModel("Расходники", ApprovedPlannedCost: 1000, ApprovedActualCost: 0, ProposedCost: 0),
                new BudgetSummaryRowViewModel("Итого", ApprovedPlannedCost: 4000, ApprovedActualCost: 2800, ProposedCost: 500, IsTotal: true),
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
    public void IncomesHaveNoProposedColumn()
    {
        // У доходов согласования нет (ADR033 §5): только план и факт, без «(одобрено)»
        var cut = Render<BudgetSummaryTable>(p => p
            .Add(x => x.Kind, BudgetItemKind.Income)
            .Add(x => x.Rows,
            [
                new BudgetSummaryRowViewModel("Спонсоры", ApprovedPlannedCost: 10000, ApprovedActualCost: 7000, ProposedCost: 0),
                new BudgetSummaryRowViewModel("Итого", ApprovedPlannedCost: 10000, ApprovedActualCost: 7000, ProposedCost: 0, IsTotal: true),
            ]));

        cut.FindAll("th").Select(th => th.TextContent.Trim()).ToArray()
            .ShouldBe(["Категория", "План", "Факт"]);
        cut.FindAll(".join-price").Select(e => e.TextContent).ToArray()
            .ShouldBe(["10000 ₽", "7000 ₽", "10000 ₽", "7000 ₽"]);
    }

    [Fact]
    public void RendersKopecksWhenPresent()
    {
        var cut = Render<BudgetSummaryTable>(p => p
            .Add(x => x.Kind, BudgetItemKind.Expense)
            .Add(x => x.Rows,
            [
                new BudgetSummaryRowViewModel("Расходники", ApprovedPlannedCost: 49.90m, ApprovedActualCost: 149.70m, ProposedCost: 0),
            ]));

        // Копейки показываются только если есть
        cut.FindAll(".join-price").Select(e => e.TextContent).ToArray()
            .ShouldBe(["49,9 ₽", "149,7 ₽", "0 ₽"]);
    }

    [Theory]
    [InlineData(BudgetItemKind.Expense, "Расходов пока нет")]
    [InlineData(BudgetItemKind.Income, "Доходов пока нет")]
    public void EmptyRowsShowPlaceholder(BudgetItemKind kind, string placeholder)
    {
        var cut = Render<BudgetSummaryTable>(p => p
            .Add(x => x.Kind, kind)
            .Add(x => x.Rows, []));

        cut.Markup.ShouldContain(placeholder);
    }
}
