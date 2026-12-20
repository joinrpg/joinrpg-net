namespace JoinRpg.DomainTypes.Finances;

/// <summary>
/// Состояние согласования статьи бюджета (ADR030). У дохода (ADR033) согласования нет:
/// он сразу <see cref="Approved"/>, а <see cref="Rejected"/> означает «удалён».
/// </summary>
public enum BudgetItemState
{
    Proposed,
    Approved,
    Rejected,
}

/// <summary>Сегмент снапшота пути категории расхода (от корня к листу).</summary>
public record BudgetCategoryBriefInfo(
    BudgetCategoryIdentification CategoryId,
    string Name);

/// <summary>
/// Категория расхода проекта (ADR030) — узел дерева. Плоский список отдаётся UI для
/// автодополнения поля пути и фильтра грида; пути строит клиент.
/// </summary>
/// <param name="HasActiveDirectExpenses">Есть ли у категории хотя бы один привязанный
/// расход не в состоянии Rejected — по этому флагу сервис строит подсказки путей. Считается по
/// статьям того же вида, что и категория (у категории доходов — по доходам).</param>
/// <param name="FullPath">Полный путь категории от корня через «\» (например
/// «Аренда базы\Жилые корпуса») — тот же формат, что вводится в поле «Категория».</param>
public record BudgetCategoryInfo(
    BudgetCategoryIdentification CategoryId,
    string Name,
    BudgetCategoryIdentification? ParentCategoryId,
    bool IsActive,
    bool HasActiveDirectExpenses,
    string FullPath,
    BudgetItemKind Kind);

/// <summary>
/// Статья бюджета проекта — расход (ADR030) или прочий доход (ADR033): план (количество × цена)
/// и, позже, факт (количество × цена). Description — markdown. Доменный тип данных — сущность
/// DataModel за пределы Dal не прокидывается.
/// </summary>
public record BudgetItemInfo(
    BudgetItemIdentification BudgetItemId,
    string Name,
    MarkdownString? Description,
    IReadOnlyCollection<BudgetCategoryBriefInfo> CategoryPath,
    int PlannedQuantity,
    decimal PlannedPrice,
    int? ActualQuantity,
    decimal? ActualPrice,
    DateOnly? OccurredAt,
    BudgetItemState State,
    UserIdentification MasterId,
    UserIdentification CreatedById,
    BudgetItemKind Kind)
{
    public decimal PlannedCost => BudgetItemCost.Planned(PlannedQuantity, PlannedPrice);

    public decimal? ActualCost => BudgetItemCost.Actual(ActualQuantity, ActualPrice);

    /// <summary>
    /// Влияние статьи на «Деньги на руках» мастера — неотрицательная сумма, знак ставит место
    /// использования (расход вычитается, доход прибавляется). У расхода — фактическая сумма, если
    /// расход одобрен, иначе 0 (в том числе одобренный без факта и отклонённый). У дохода —
    /// фактическая сумма (0 без факта), если доход не удалён (<see cref="BudgetItemState.Rejected"/>).
    /// </summary>
    public decimal ActualBalanceEffect => Kind switch
    {
        BudgetItemKind.Income => State == BudgetItemState.Rejected ? 0 : ActualCost ?? 0,
        _ => State switch
        {
            BudgetItemState.Approved => ActualCost ?? 0,
            _ => 0,
        },
    };

    /// <summary>
    /// Влияние расхода на колонку «Запланировано» баланса мастера: отклонённые — 0,
    /// одобренные с фактом (уже учтены в <see cref="ActualBalanceEffect"/>) — 0,
    /// остальные (одобренные без факта, на рассмотрении) — факт, если он есть, иначе план.
    /// У дохода — всегда 0: плана доходов в балансах мастеров нет (ADR033 §5).
    /// </summary>
    public decimal PlannedBalanceEffect => Kind switch
    {
        BudgetItemKind.Income => 0,
        _ => State switch
        {
            BudgetItemState.Rejected => 0,
            BudgetItemState.Approved when ActualCost is not null => 0,
            _ => ActualCost ?? PlannedCost,
        },
    };
}
