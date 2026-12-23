using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Finances;

namespace JoinRpg.WebPortal.Models.Test.Money;

public class BudgetSummaryViewModelTest
{
    private static readonly ProjectIdentification ProjectId = new(1);

    private static BudgetItemInfo Expense(
        int id,
        BudgetItemState state,
        int plannedQuantity,
        decimal plannedPrice,
        int? actualQuantity = null,
        decimal? actualPrice = null,
        int[]? categoryIds = null,
        params string[] categoryPath)
        => new(
            new BudgetItemIdentification(ProjectId, id),
            $"Расход {id}",
            Description: null,
            [.. categoryPath.Select((name, index) => new BudgetCategoryBriefInfo(
                new BudgetCategoryIdentification(ProjectId, categoryIds?[index] ?? 100 + index), name))],
            plannedQuantity,
            plannedPrice,
            actualQuantity,
            actualPrice,
            OccurredAt: null,
            state,
            MasterId: new UserIdentification(2),
            CreatedById: new UserIdentification(2),
            BudgetItemKind.Expense);

    [Fact]
    public void Build_GroupsByCategoryPath_AndSumsByState()
    {
        BudgetItemInfo[] expenses =
        [
            Expense(1, BudgetItemState.Approved, 2, 100, 2, 90, categoryIds: [100, 101], categoryPath: ["Аренда базы", "Жилые корпуса"]),
            Expense(2, BudgetItemState.Proposed, 1, 50, categoryIds: [100, 101], categoryPath: ["Аренда базы", "Жилые корпуса"]),
            Expense(3, BudgetItemState.Approved, 3, 10, categoryIds: [300], categoryPath: ["Транспорт"]),
        ];

        var summary = BudgetSummaryBuilder.Build(BudgetItemKind.Expense, expenses);

        var categories = summary.Rows.Where(r => !r.IsTotal).ToArray();
        categories.Length.ShouldBe(3);
        var rent = categories.First(r => r.CategoryPath == "Аренда базы\\Жилые корпуса");
        rent.ApprovedPlannedCost.ShouldBe(200);
        rent.ApprovedActualCost.ShouldBe(180);
        rent.ProposedCost.ShouldBe(50);
        var rentTotal = categories.First(r => r.CategoryPath == "Аренда базы");
        rentTotal.ApprovedPlannedCost.ShouldBe(200);
        rentTotal.ApprovedActualCost.ShouldBe(180);
        rentTotal.ProposedCost.ShouldBe(50);
        var transport = categories.First(r => r.CategoryPath == "Транспорт");
        transport.ApprovedPlannedCost.ShouldBe(30);
        transport.ApprovedActualCost.ShouldBe(0);
        transport.ProposedCost.ShouldBe(0);

        // Итого — сумма по расходам, а не по строкам: агрегация подкатегорий
        // в родителей не должна давать двойной счёт.
        var total = summary.Rows.Last();
        total.IsTotal.ShouldBeTrue();
        total.CategoryPath.ShouldBe("Итого");
        total.ApprovedPlannedCost.ShouldBe(230);
        total.ApprovedActualCost.ShouldBe(180);
        total.ProposedCost.ShouldBe(50);
    }

    [Fact]
    public void Build_ParentCategoryWithoutDirectExpenses_AppearsWithSubtreeSums()
    {
        BudgetItemInfo[] expenses =
        [
            Expense(1, BudgetItemState.Approved, 1, 100, 1, 100, categoryPath: ["Аренда базы", "Жилые корпуса"]),
        ];

        var summary = BudgetSummaryBuilder.Build(BudgetItemKind.Expense, expenses);

        var categories = summary.Rows.Where(r => !r.IsTotal).ToArray();
        categories.Length.ShouldBe(2);
        var rentTotal = categories.First(r => r.CategoryPath == "Аренда базы");
        rentTotal.ApprovedPlannedCost.ShouldBe(100);
        rentTotal.ApprovedActualCost.ShouldBe(100);
        var rent = categories.First(r => r.CategoryPath == "Аренда базы\\Жилые корпуса");
        rent.ApprovedPlannedCost.ShouldBe(100);
        rent.ApprovedActualCost.ShouldBe(100);
        // Итог = 100, а не 200: самый очевидный кандидат на двойной счёт.
        var total = summary.Rows.Last();
        total.IsTotal.ShouldBeTrue();
        total.ApprovedPlannedCost.ShouldBe(100);
        total.ApprovedActualCost.ShouldBe(100);
    }

    [Fact]
    public void Build_RejectedOnlySubtree_DoesNotCreateParentRow()
    {
        BudgetItemInfo[] expenses =
        [
            Expense(1, BudgetItemState.Rejected, 1, 100, 1, 100, categoryPath: ["Аренда базы", "Жилые корпуса"]),
        ];

        var summary = BudgetSummaryBuilder.Build(BudgetItemKind.Expense, expenses);

        summary.Rows.Where(r => !r.IsTotal).ShouldBeEmpty();
        // Строка «Итого» показывается всегда, даже когда все суммы нулевые.
        var total = summary.Rows.Single();
        total.IsTotal.ShouldBeTrue();
        total.ApprovedPlannedCost.ShouldBe(0);
        total.ApprovedActualCost.ShouldBe(0);
        total.ProposedCost.ShouldBe(0);
    }

    [Fact]
    public void Build_EmptyCategoryPath_DoesNotCreateRow()
    {
        BudgetItemInfo[] expenses =
        [
            Expense(1, BudgetItemState.Approved, 1, 100, 1, 100, categoryPath: []),
        ];

        var summary = BudgetSummaryBuilder.Build(BudgetItemKind.Expense, expenses);

        summary.Rows.Where(r => !r.IsTotal).ShouldBeEmpty();
        // Расход без категории не даёт строки категории, но входит в «Итого».
        var total = summary.Rows.Single();
        total.IsTotal.ShouldBeTrue();
        total.ApprovedPlannedCost.ShouldBe(100);
        total.ApprovedActualCost.ShouldBe(100);
    }

    [Fact]
    public void Build_ExcludesRejectedFromAllSums()
    {
        BudgetItemInfo[] expenses =
        [
            Expense(1, BudgetItemState.Rejected, 1, 100, 1, 100, categoryIds: [100], categoryPath: ["Аренда базы"]),
            Expense(2, BudgetItemState.Proposed, 2, 20, categoryIds: [300], categoryPath: ["Транспорт"]),
        ];

        var summary = BudgetSummaryBuilder.Build(BudgetItemKind.Expense, expenses);

        var categories = summary.Rows.Where(r => !r.IsTotal).ToArray();
        categories.Length.ShouldBe(1);
        categories.Single().CategoryPath.ShouldBe("Транспорт");
        categories.Single().ProposedCost.ShouldBe(40);
        summary.Rows.Last().ProposedCost.ShouldBe(40);
        summary.Rows.Last().ApprovedActualCost.ShouldBe(0);
    }

    [Fact]
    public void Build_SameNameDifferentIds_AreSeparateRows()
    {
        BudgetItemInfo[] expenses =
        [
            Expense(1, BudgetItemState.Approved, 1, 100, categoryIds: [100], categoryPath: ["Прочее"]),
            Expense(2, BudgetItemState.Approved, 1, 200, categoryIds: [200], categoryPath: ["Прочее"]),
        ];

        var summary = BudgetSummaryBuilder.Build(BudgetItemKind.Expense, expenses);

        // Категории зовутся одинаково, но id разные — строки должны быть раздельными.
        var categories = summary.Rows.Where(r => !r.IsTotal).ToArray();
        categories.Length.ShouldBe(2);
        categories.Sum(r => r.ApprovedPlannedCost).ShouldBe(300);
        summary.Rows.Last().ApprovedPlannedCost.ShouldBe(300);
    }

    [Fact]
    public void Build_ProposedWithActual_UsesActualCost()
    {
        BudgetItemInfo[] expenses =
        [
            Expense(1, BudgetItemState.Proposed, 2, 50, 2, 45, categoryPath: ["Аренда базы"]),
        ];

        var summary = BudgetSummaryBuilder.Build(BudgetItemKind.Expense, expenses);

        summary.Rows.Where(r => !r.IsTotal).Single().ProposedCost.ShouldBe(90);
        summary.Rows.Last().ProposedCost.ShouldBe(90);
    }

    [Fact]
    public void Build_ApprovedWithoutActual_CountsOnlyIntoPlanned()
    {
        BudgetItemInfo[] expenses =
        [
            Expense(1, BudgetItemState.Approved, 3, 10, categoryPath: ["Аренда базы"]),
        ];

        var summary = BudgetSummaryBuilder.Build(BudgetItemKind.Expense, expenses);

        summary.Rows.Where(r => !r.IsTotal).Single().ApprovedPlannedCost.ShouldBe(30);
        summary.Rows.Where(r => !r.IsTotal).Single().ApprovedActualCost.ShouldBe(0);
        summary.Rows.Last().ApprovedActualCost.ShouldBe(0);
    }

    [Fact]
    public void Build_SumsKopeckCostsAcrossExpenses()
    {
        BudgetItemInfo[] expenses =
        [
            Expense(1, BudgetItemState.Approved, 1, 49.90m, categoryIds: [100], categoryPath: ["Аренда базы"]),
            Expense(2, BudgetItemState.Approved, 1, 100.10m, categoryIds: [100], categoryPath: ["Аренда базы"]),
        ];

        var summary = BudgetSummaryBuilder.Build(BudgetItemKind.Expense, expenses);

        // 49,90 + 100,10 = 150,00 — копейки не теряются при суммировании
        summary.Rows.Where(r => !r.IsTotal).Single().ApprovedPlannedCost.ShouldBe(150.00m);
        summary.Rows.Last().ApprovedPlannedCost.ShouldBe(150.00m);
        summary.Rows.Last().ApprovedActualCost.ShouldBe(0m);
    }

    // Доход сразу Approved, удалённый — Rejected (ADR033 §4)
    private static BudgetItemInfo Income(
        int id,
        BudgetItemState state,
        int plannedQuantity,
        decimal plannedPrice,
        int? actualQuantity = null,
        decimal? actualPrice = null,
        int[]? categoryIds = null,
        params string[] categoryPath)
        => Expense(id, state, plannedQuantity, plannedPrice, actualQuantity, actualPrice, categoryIds, categoryPath) with { Kind = BudgetItemKind.Income };

    [Fact]
    public void Build_Incomes_SumsPlanAndFactOverCategoryTree()
    {
        BudgetItemInfo[] incomes =
        [
            Income(1, BudgetItemState.Approved, 1, 10000, 1, 7000, categoryIds: [100, 101], categoryPath: ["Спонсоры", "Магазины"]),
            Income(2, BudgetItemState.Approved, 5, 200, categoryIds: [100, 102], categoryPath: ["Спонсоры", "Частные"]),
            Income(3, BudgetItemState.Approved, 1, 3000, 1, 3000, categoryIds: [300], categoryPath: ["Залог за базу"]),
        ];

        var summary = BudgetSummaryBuilder.Build(BudgetItemKind.Income, incomes);

        summary.Kind.ShouldBe(BudgetItemKind.Income);
        var categories = summary.Rows.Where(r => !r.IsTotal).ToDictionary(r => r.CategoryPath);
        categories.Keys.ShouldBe(["Залог за базу", "Спонсоры", "Спонсоры\\Магазины", "Спонсоры\\Частные"], ignoreOrder: true);
        categories["Спонсоры"].ApprovedPlannedCost.ShouldBe(11000);
        categories["Спонсоры"].ApprovedActualCost.ShouldBe(7000);
        categories["Спонсоры\\Частные"].ApprovedPlannedCost.ShouldBe(1000);
        categories["Спонсоры\\Частные"].ApprovedActualCost.ShouldBe(0);

        var total = summary.Rows.Last();
        total.IsTotal.ShouldBeTrue();
        total.ApprovedPlannedCost.ShouldBe(14000);
        total.ApprovedActualCost.ShouldBe(10000);
        // Доходы не бывают на рассмотрении
        summary.Rows.ShouldAllBe(r => r.ProposedCost == 0);
    }

    [Fact]
    public void Build_Incomes_DeletedNotCounted()
    {
        BudgetItemInfo[] incomes =
        [
            Income(1, BudgetItemState.Rejected, 1, 10000, 1, 10000, categoryIds: [100], categoryPath: ["Спонсоры"]),
            Income(2, BudgetItemState.Approved, 1, 500, 1, 500, categoryIds: [200], categoryPath: ["Мерч"]),
        ];

        var summary = BudgetSummaryBuilder.Build(BudgetItemKind.Income, incomes);

        // Категория только из удалённых доходов строки не даёт
        summary.Rows.Where(r => !r.IsTotal).Select(r => r.CategoryPath).ShouldBe(["Мерч"]);
        summary.Rows.Last().ApprovedPlannedCost.ShouldBe(500);
        summary.Rows.Last().ApprovedActualCost.ShouldBe(500);
    }

    [Fact]
    public void Build_OtherKind_Throws()
    {
        BudgetItemInfo[] items = [Expense(1, BudgetItemState.Approved, 1, 100, categoryPath: ["Аренда базы"])];

        _ = Should.Throw<ArgumentException>(() => BudgetSummaryBuilder.Build(BudgetItemKind.Income, items));
    }
}
