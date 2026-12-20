namespace JoinRpg.DomainTypes.Finances;

/// <summary>
/// Вид статьи бюджета (ADR033): расход или прочий доход. У категории — тот же признак, деревья
/// категорий расходов и доходов не пересекаются. Вид статьи после создания не меняется.
/// </summary>
public enum BudgetItemKind
{
    Expense = 0,
    Income = 1,
}
