using System.ComponentModel.DataAnnotations;
using JoinRpg.Web.Finances.BudgetItems;

namespace JoinRpg.Web.Finances.Incomes;

/// <summary>
/// Статус дохода для грида и формы (ADR033 §4): согласования у дохода нет, поэтому статус — только
/// получены ли деньги и не удалён ли доход.
/// </summary>
public enum IncomeStatusView
{
    [Display(Name = "Запланирован", Description = "Доход ожидается, деньги ещё не получены")]
    Planned,

    [Display(Name = "Получен", Description = "Деньги получены мастером и учтены у него на руках")]
    Received,

    [Display(Name = "Удалён", Description = "Доход удалён и не учитывается ни в каких суммах")]
    Deleted,
}

public static class IncomeStatusViewExtensions
{
    /// <summary>Статус дохода: удалён (<see cref="BudgetItemStateView.Rejected"/>) или получен ли факт.
    /// Доход не бывает на рассмотрении — <see cref="BudgetItemStateView.Proposed"/> здесь ошибка данных.</summary>
    public static IncomeStatusView ToIncomeStatus(this BudgetItemStateView state, bool hasActualCost) => (state, hasActualCost) switch
    {
        (BudgetItemStateView.Approved, false) => IncomeStatusView.Planned,
        (BudgetItemStateView.Approved, true) => IncomeStatusView.Received,
        (BudgetItemStateView.Rejected, _) => IncomeStatusView.Deleted,
        _ => throw new ArgumentOutOfRangeException(nameof(state)),
    };
}
