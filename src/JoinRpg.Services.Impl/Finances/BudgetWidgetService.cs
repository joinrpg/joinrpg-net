using JoinRpg.Data.Interfaces.Finances;
using JoinRpg.DomainTypes.Finances;

namespace JoinRpg.Services.Impl.Finances;

/// <summary>
/// Сервис сводки бюджета по завершённым периодам для виджета бюджета. Операции (взносы
/// и возвраты) читаются одним запросом с Start завершённого года, доход периода — сумма
/// всех операций в нём (возвраты отрицательные и вычитаются) плюс факт прочих доходов
/// (ADR033 §7): доход учитывается, если не удалён (не Rejected), у него есть фактическая сумма
/// и дата, попадающая в период. Расход учитывается, только если одобрен, у него есть
/// фактическая сумма и дата, попадающая в период.
/// </summary>
internal class BudgetWidgetService(
    IFinanceOperationsRepository financeOperationsRepository,
    IBudgetItemRepository budgetItemRepository) : IBudgetWidgetService
{
    public async Task<BudgetReport> LoadBudgetReport(ProjectIdentification budgetProject, DateOnly today)
    {
        var periods = BudgetPeriods.For(today);
        var from = periods.Single(period => period.Kind == BudgetPeriodKind.CompletedYear).Start;

        var operations = await financeOperationsRepository.GetApprovedMoneyOperations(budgetProject, from);
        var expenses = await budgetItemRepository.GetBudgetItems(budgetProject, BudgetItemKind.Expense);
        var incomes = await budgetItemRepository.GetBudgetItems(budgetProject, BudgetItemKind.Income);

        var sums = periods.Select(period =>
        {
            var operationsIncome = operations
                .Where(operation => InPeriod(period, operation.Date))
                .Sum(operation => (decimal)operation.AmountRubles);
            var otherIncome = incomes
                .Where(i => i.State != BudgetItemState.Rejected
                    && i.ActualCost is not null
                    && i.OccurredAt is { } receivedAt
                    && receivedAt >= from
                    && InPeriod(period, receivedAt))
                .Sum(i => i.ActualCost ?? 0m);
            var income = operationsIncome + otherIncome;
            var expense = expenses
                .Where(e => e.State == BudgetItemState.Approved
                    && e.ActualCost is not null
                    && e.OccurredAt is { } spentAt
                    && spentAt >= from
                    && InPeriod(period, spentAt))
                .Sum(e => e.ActualCost ?? 0m);
            return new BudgetPeriodSums(period.Kind, period.Start, income, expense);
        }).ToArray();

        return new BudgetReport(sums);
    }

    private static bool InPeriod(BudgetPeriod period, DateOnly date)
        => date >= period.Start && (period.ExclusiveEnd is null || date < period.ExclusiveEnd);
}
