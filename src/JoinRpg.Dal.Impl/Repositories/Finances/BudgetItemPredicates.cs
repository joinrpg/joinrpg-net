namespace JoinRpg.Dal.Impl.Repositories;

internal static class BudgetItemPredicates
{
    /// <summary>
    /// Фактическая трата с датой в полуинтервале [<paramref name="fromUtc"/>, <paramref name="toUtc"/>):
    /// одобренный расход с заполненным фактом и датой трат внутри периода. Доход (ADR033) тратой
    /// не считается, даже одобренный с фактом.
    /// </summary>
    /// <remarks>
    /// Единственный источник условия «фактическая трата за период» в запросах
    /// (например, <c>BudgetItemRepositoryImpl.HasActualExpensesInPeriod</c>). За соответствием
    /// условия следит тест-страж <c>BudgetItemPredicatesTest</c>: он перебирает все значения
    /// <c>BudgetItemState</c> и <c>BudgetItemKind</c> и граничные случаи по факту и обеим границам периода.
    /// </remarks>
    public static Expression<Func<BudgetItem, bool>> ActualSpendingInPeriod(DateTime fromUtc, DateTime toUtc)
        => e => e.Kind == BudgetItemKind.Expense
            && e.State == BudgetItemState.Approved
            && e.ActualQuantity != null
            && e.OccurredAt >= fromUtc
            && e.OccurredAt < toUtc;
}
