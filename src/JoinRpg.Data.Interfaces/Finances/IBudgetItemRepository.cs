namespace JoinRpg.Data.Interfaces;

/// <summary>
/// Чтение статей бюджета проекта (ADR030, ADR033). Возвращает доменные типы, не DataModel —
/// преобразование в internal-маппере в Dal (паттерн RoomCategoryPlanMapper, ADR018).
/// Методы чтения принимают вид статьи (ADR033 §2): расходы и доходы попадают к вызывающему
/// только явно, по одному виду за запрос.
/// </summary>
public interface IBudgetItemRepository
{
    /// <summary>Статьи бюджета проекта вида <paramref name="kind"/>, отсортированные по UpdatedAt desc (последние обновлённые — вверху), tie-breaker — BudgetItemId desc.</summary>
    Task<IReadOnlyCollection<BudgetItemInfo>> GetBudgetItems(ProjectIdentification projectId, BudgetItemKind kind);

    /// <inheritdoc cref="GetBudgetItems(ProjectIdentification, BudgetItemKind)"/>
    Task<IReadOnlyCollection<BudgetItemInfo>> GetBudgetItemsByMaster(ProjectIdentification projectId, UserIdentification masterId, BudgetItemKind kind);

    /// <summary>Категории проекта из дерева вида <paramref name="kind"/>; флаг
    /// <see cref="BudgetCategoryInfo.HasActiveDirectExpenses"/> считается по статьям того же вида.</summary>
    Task<IReadOnlyCollection<BudgetCategoryInfo>> GetCategories(ProjectIdentification projectId, BudgetItemKind kind);

    /// <summary>Была ли фактическая трата (одобренный расход с заполненным фактом) с датой в полуинтервале [<paramref name="fromUtc"/>, <paramref name="toUtc"/>). Доходы не учитываются.</summary>
    Task<bool> HasActualExpensesInPeriod(ProjectIdentification projectId, DateTime fromUtc, DateTime toUtc);
}
