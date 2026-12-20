using JoinRpg.DomainTypes.Finances;

namespace JoinRpg.DomainTypes.Test.Finances;

public class BudgetItemInfoBalanceEffectTest
{
    private static readonly ProjectIdentification ProjectId = new(1);

    private static BudgetItemInfo Expense(
        BudgetItemState state,
        int plannedQuantity,
        decimal plannedPrice,
        int? actualQuantity = null,
        decimal? actualPrice = null)
        => Item(BudgetItemKind.Expense, state, plannedQuantity, plannedPrice, actualQuantity, actualPrice);

    private static BudgetItemInfo Income(
        BudgetItemState state,
        int plannedQuantity,
        decimal plannedPrice,
        int? actualQuantity = null,
        decimal? actualPrice = null)
        => Item(BudgetItemKind.Income, state, plannedQuantity, plannedPrice, actualQuantity, actualPrice);

    private static BudgetItemInfo Item(
        BudgetItemKind kind,
        BudgetItemState state,
        int plannedQuantity,
        decimal plannedPrice,
        int? actualQuantity,
        decimal? actualPrice)
        => new(
            new BudgetItemIdentification(ProjectId, 1),
            "Аренда базы",
            Description: null,
            [],
            plannedQuantity,
            plannedPrice,
            actualQuantity,
            actualPrice,
            OccurredAt: null,
            state,
            MasterId: new UserIdentification(2),
            CreatedById: new UserIdentification(2),
            kind);

    [Fact]
    public void IncomeWithActual_CountsActualAsNonNegativeEffect()
    {
        var income = Income(BudgetItemState.Approved, 1, 5000m, 1, 4500m);

        // Знак ставит место использования: доход — положительная сумма, как и расход
        income.ActualBalanceEffect.ShouldBe(4500m);
        income.PlannedBalanceEffect.ShouldBe(0m);
    }

    [Fact]
    public void IncomeWithoutActual_CountsIntoNothing()
    {
        var income = Income(BudgetItemState.Approved, 1, 5000m);

        // Плана доходов в балансах мастеров нет (ADR033 §5)
        income.ActualBalanceEffect.ShouldBe(0m);
        income.PlannedBalanceEffect.ShouldBe(0m);
    }

    [Fact]
    public void DeletedIncomeWithActual_CountsIntoNothing()
    {
        var income = Income(BudgetItemState.Rejected, 1, 5000m, 1, 4500m);

        income.ActualBalanceEffect.ShouldBe(0m);
        income.PlannedBalanceEffect.ShouldBe(0m);
    }

    [Fact]
    public void ProposedIncomeWithActual_CountsActual()
    {
        // Доход не согласуется, Proposed у него не бывает; но не удалённый — значит учитывается
        var income = Income(BudgetItemState.Proposed, 1, 5000m, 2, 100.50m);

        income.ActualBalanceEffect.ShouldBe(201m);
        income.PlannedBalanceEffect.ShouldBe(0m);
    }

    [Fact]
    public void ApprovedWithActual_CountsIntoActualEffectOnly()
    {
        var expense = Expense(BudgetItemState.Approved, 2, 100m, 2, 90m);

        expense.ActualBalanceEffect.ShouldBe(180m);
        expense.PlannedBalanceEffect.ShouldBe(0m);
    }

    [Fact]
    public void ApprovedWithoutActual_CountsIntoPlannedEffectOnly()
    {
        var expense = Expense(BudgetItemState.Approved, 2, 100m);

        expense.ActualBalanceEffect.ShouldBe(0m);
        expense.PlannedBalanceEffect.ShouldBe(200m);
    }

    [Fact]
    public void ProposedWithoutActual_CountsIntoPlannedEffect()
    {
        var expense = Expense(BudgetItemState.Proposed, 2, 100m);

        expense.ActualBalanceEffect.ShouldBe(0m);
        expense.PlannedBalanceEffect.ShouldBe(200m);
    }

    [Fact]
    public void ProposedWithActual_CountsActualIntoPlannedEffect()
    {
        var expense = Expense(BudgetItemState.Proposed, 2, 100m, 2, 80m);

        expense.ActualBalanceEffect.ShouldBe(0m);
        expense.PlannedBalanceEffect.ShouldBe(160m);
    }

    [Fact]
    public void RejectedWithActual_CountsIntoNothing()
    {
        var expense = Expense(BudgetItemState.Rejected, 2, 100m, 2, 90m);

        expense.ActualBalanceEffect.ShouldBe(0m);
        expense.PlannedBalanceEffect.ShouldBe(0m);
    }

    [Fact]
    public void ApprovedWithKopeckActual_CountsIntoActualEffectOnly()
    {
        var expense = Expense(BudgetItemState.Approved, 3, 49.90m, 3, 49.90m);

        expense.ActualBalanceEffect.ShouldBe(149.70m);
        expense.PlannedBalanceEffect.ShouldBe(0m);
    }

    [Fact]
    public void ProposedWithKopeckPlan_CountsKopeckPlanIntoPlannedEffect()
    {
        var expense = Expense(BudgetItemState.Proposed, 3, 49.90m);

        expense.ActualBalanceEffect.ShouldBe(0m);
        expense.PlannedBalanceEffect.ShouldBe(149.70m);
    }
}
