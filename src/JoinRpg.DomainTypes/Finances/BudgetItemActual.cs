namespace JoinRpg.DomainTypes.Finances;

/// <summary>
/// Факт статьи бюджета (ADR030, ADR033): сколько и почём реально потрачено или получено, и когда.
/// </summary>
/// <param name="Quantity">Фактическое количество</param>
/// <param name="Price">Фактическая цена</param>
/// <param name="OccurredAt">Дата траты (у расхода) или получения денег (у дохода)</param>
public record BudgetItemActual(int Quantity, decimal Price, DateOnly OccurredAt)
{
    /// <summary>Фактическая стоимость: количество × цена.</summary>
    public decimal Cost => Quantity * Price;
}
