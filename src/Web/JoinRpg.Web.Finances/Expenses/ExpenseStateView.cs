using System.ComponentModel.DataAnnotations;
using JoinRpg.DomainTypes.Finances;

namespace JoinRpg.Web.Finances.Expenses;

public enum ExpenseStateView
{
    [Display(Name = "На рассмотрении")]
    Proposed,

    [Display(Name = "Одобрен")]
    Approved,

    [Display(Name = "Отклонён")]
    Rejected,
}

public static class ExpenseStateViewExtensions
{
    public static ExpenseStateView ToView(this BudgetItemState state) => state switch
    {
        BudgetItemState.Proposed => ExpenseStateView.Proposed,
        BudgetItemState.Approved => ExpenseStateView.Approved,
        BudgetItemState.Rejected => ExpenseStateView.Rejected,
        _ => throw new ArgumentOutOfRangeException(nameof(state)),
    };
}
