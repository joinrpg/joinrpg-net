using JoinRpg.DomainTypes.Finances;
using JoinRpg.Helpers;
using JoinRpg.Web.Finances.BudgetItems;
using Shouldly;
using Xunit;

namespace JoinRpg.Web.Finances.Test;

public class BudgetItemStateViewTest
{
    [Theory]
    [InlineData(BudgetItemState.Proposed, BudgetItemStateView.Proposed)]
    [InlineData(BudgetItemState.Approved, BudgetItemStateView.Approved)]
    [InlineData(BudgetItemState.Rejected, BudgetItemStateView.Rejected)]
    public void MapsDomainStateToView(BudgetItemState domainState, BudgetItemStateView expected)
        => domainState.ToView().ShouldBe(expected);

    [Theory]
    [InlineData(BudgetItemStateView.Proposed, "На рассмотрении")]
    [InlineData(BudgetItemStateView.Approved, "Одобрен")]
    [InlineData(BudgetItemStateView.Rejected, "Отклонён")]
    public void DisplayNamesAreRussian(BudgetItemStateView state, string expectedName)
        => state.GetDisplayName().ShouldBe(expectedName);
}
