namespace JoinRpg.DomainTypes.Finances;

/// <summary>
/// Арифметика стоимости статьи бюджета (ADR030): план и факт — количество × цена.
/// Общая для <see cref="BudgetItemInfo"/> и кода, работающего с сущностью статьи напрямую.
/// </summary>
public static class BudgetItemCost
{
    /// <summary>Плановая стоимость: количество × цена.</summary>
    public static decimal Planned(int quantity, decimal price) => quantity * price;

    /// <summary>Фактическая стоимость, если факт заполнен, иначе null.</summary>
    public static decimal? Actual(int? quantity, decimal? price)
        => quantity is { } q && price is { } p ? q * p : null;
}
