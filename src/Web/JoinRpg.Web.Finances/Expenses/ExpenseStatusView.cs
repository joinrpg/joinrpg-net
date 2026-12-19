using System.ComponentModel.DataAnnotations;
using JoinRpg.Web.Finances.BudgetItems;

namespace JoinRpg.Web.Finances.Expenses;

/// <summary>
/// Комбинированный статус расхода для грида и формы: состояние согласования + фактически ли сделана трата.
/// </summary>
public enum ExpenseStatusView
{
    [Display(Name = "Запрошен", Description = "Расход на одобрении у ответственного мастера, фактически не сделан")]
    Requested,

    [Display(Name = "Потрачен без согласования", Description = "Расход был фактически сделан, но пока еще не одобрен ответственным мастером")]
    SpentUnapproved,

    [Display(Name = "Запланирован", Description = "Расход спланирован и одобрен ответственным мастером")]
    Planned,

    [Display(Name = "Потрачен", Description = "Расход фактически сделан в пределах одобренной суммы")]
    Spent,

    [Display(Name = "Удален", Description = "Расход фактически не был потрачен и отменен")]
    Deleted,

    [Display(Name = "Не согласован", Description = "Расход был фактически сделан, но в согласовании ответственным мастером отказано")]
    NotApproved,
}

public static class ExpenseStatusViewExtensions
{
    /// <summary>Статус для грида: согласование расхода + признак фактической траты.</summary>
    public static ExpenseStatusView ToExpenseStatus(this BudgetItemStateView state, bool hasActualCost) => (state, hasActualCost) switch
    {
        (BudgetItemStateView.Proposed, false) => ExpenseStatusView.Requested,
        (BudgetItemStateView.Proposed, true) => ExpenseStatusView.SpentUnapproved,
        (BudgetItemStateView.Approved, false) => ExpenseStatusView.Planned,
        (BudgetItemStateView.Approved, true) => ExpenseStatusView.Spent,
        (BudgetItemStateView.Rejected, false) => ExpenseStatusView.Deleted,
        (BudgetItemStateView.Rejected, true) => ExpenseStatusView.NotApproved,
        _ => throw new ArgumentOutOfRangeException(nameof(state)),
    };
}
