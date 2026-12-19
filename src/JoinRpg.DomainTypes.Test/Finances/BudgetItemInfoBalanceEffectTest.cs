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
            CreatedById: new UserIdentification(2));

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
