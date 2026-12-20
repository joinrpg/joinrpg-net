namespace JoinRpg.DomainTypes.Finances;

/// <summary>
/// Поля формы статьи бюджета (ADR030, ADR033) — у расхода и дохода одинаковые: план
/// (количество × цена), необязательный факт (количество × цена), категория и описание.
/// Смысл <see cref="MasterId"/> зависит от вида статьи — см. операции сервиса статей бюджета.
/// </summary>
/// <param name="MasterId">Мастер статьи: у расхода — понёсший расход, у дохода — получивший деньги на руки</param>
/// <param name="Name">Название статьи</param>
/// <param name="CategoryPath">Полный путь категории через «\», «Аренда базы\Жилые корпуса»; категорию
/// ищут или создают в дереве того же вида, что и статья</param>
/// <param name="PlannedQuantity">Плановое количество</param>
/// <param name="PlannedPrice">Плановая цена</param>
/// <param name="OccurredAt">Дата расхода или дохода; может быть указана и у статьи без факта</param>
/// <param name="Description">Описание (markdown)</param>
/// <param name="ActualQuantity">Фактическое количество; задаётся только в паре с <paramref name="ActualPrice"/></param>
/// <param name="ActualPrice">Фактическая цена; задаётся только в паре с <paramref name="ActualQuantity"/></param>
public record BudgetItemFields(
    UserIdentification MasterId,
    string Name,
    string CategoryPath,
    int PlannedQuantity,
    decimal PlannedPrice,
    DateOnly? OccurredAt,
    MarkdownString? Description,
    int? ActualQuantity = null,
    decimal? ActualPrice = null)
{
    /// <summary>Плановая стоимость: количество × цена.</summary>
    public decimal PlannedCost => BudgetItemCost.Planned(PlannedQuantity, PlannedPrice);

    /// <summary>Фактическая стоимость, если факт заполнен, иначе null.</summary>
    public decimal? ActualCost => BudgetItemCost.Actual(ActualQuantity, ActualPrice);

    /// <summary>Факт задаётся только парой «количество + цена»: оба поля или ни одного.</summary>
    /// <exception cref="JoinValidationException">Задано только одно из полей факта.</exception>
    public void ValidateActualPair()
    {
        if ((ActualQuantity is null) != (ActualPrice is null))
        {
            throw new JoinValidationException("TODO[Localize]: факт задаётся парой — укажите и количество, и цену, или ни одного из них");
        }
    }
}
