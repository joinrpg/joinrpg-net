using JoinRpg.DomainTypes.Finances;
using JoinRpg.Helpers;
using JoinRpg.Web.Finances.Expenses;
using Shouldly;
using Xunit;

namespace JoinRpg.Web.Finances.Test;

public class ExpenseStateViewTest
{
    [Theory]
    [InlineData(BudgetItemState.Proposed, ExpenseStateView.Proposed)]
    [InlineData(BudgetItemState.Approved, ExpenseStateView.Approved)]
    [InlineData(BudgetItemState.Rejected, ExpenseStateView.Rejected)]
    public void MapsDomainStateToView(BudgetItemState domainState, ExpenseStateView expected)
        => domainState.ToView().ShouldBe(expected);

    [Theory]
    [InlineData(ExpenseStateView.Proposed, "На рассмотрении")]
    [InlineData(ExpenseStateView.Approved, "Одобрен")]
    [InlineData(ExpenseStateView.Rejected, "Отклонён")]
    public void DisplayNamesAreRussian(ExpenseStateView state, string expectedName)
        => state.GetDisplayName().ShouldBe(expectedName);
}
