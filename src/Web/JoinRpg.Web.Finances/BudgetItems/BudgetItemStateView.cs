using System.ComponentModel.DataAnnotations;
using JoinRpg.DomainTypes.Finances;

namespace JoinRpg.Web.Finances.BudgetItems;

/// <summary>
/// Состояние согласования статьи бюджета (ADR033). Подписи — расходные: у дохода согласования нет,
/// и в UI доходов показывается <see cref="Incomes.IncomeStatusView"/>.
/// </summary>
public enum BudgetItemStateView
{
    [Display(Name = "На рассмотрении")]
    Proposed,

    [Display(Name = "Одобрен")]
    Approved,

    [Display(Name = "Отклонён")]
    Rejected,
}

public static class BudgetItemStateViewExtensions
{
    public static BudgetItemStateView ToView(this BudgetItemState state) => state switch
    {
        BudgetItemState.Proposed => BudgetItemStateView.Proposed,
        BudgetItemState.Approved => BudgetItemStateView.Approved,
        BudgetItemState.Rejected => BudgetItemStateView.Rejected,
        _ => throw new ArgumentOutOfRangeException(nameof(state)),
    };
}
