using JoinRpg.Helpers;
using JoinRpg.Web.Finances.BudgetItems;
using JoinRpg.Web.Finances.Incomes;
using Shouldly;
using Xunit;

namespace JoinRpg.Web.Finances.Test;

/// <summary>Статус дохода (ADR033 §4): согласования нет — только получен ли факт и не удалён ли доход.</summary>
public class IncomeStatusViewTest
{
    [Theory]
    [InlineData(BudgetItemStateView.Approved, false, IncomeStatusView.Planned)]
    [InlineData(BudgetItemStateView.Approved, true, IncomeStatusView.Received)]
    [InlineData(BudgetItemStateView.Rejected, false, IncomeStatusView.Deleted)]
    [InlineData(BudgetItemStateView.Rejected, true, IncomeStatusView.Deleted)]
    public void MapsStateAndFactToStatus(BudgetItemStateView state, bool hasActualCost, IncomeStatusView expected)
        => state.ToIncomeStatus(hasActualCost).ShouldBe(expected);

    [Fact]
    public void ProposedIncomeIsDataError()
        => Should.Throw<ArgumentOutOfRangeException>(() => BudgetItemStateView.Proposed.ToIncomeStatus(hasActualCost: false));

    [Theory]
    [InlineData(IncomeStatusView.Planned, "Запланирован")]
    [InlineData(IncomeStatusView.Received, "Получен")]
    [InlineData(IncomeStatusView.Deleted, "Удалён")]
    public void DisplayNamesAreRussian(IncomeStatusView status, string expectedName)
        => status.GetDisplayName().ShouldBe(expectedName);
}
