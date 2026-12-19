namespace JoinRpg.Data.Interfaces;

/// <summary>
/// Чтение статей бюджета проекта (ADR030, ADR033). Возвращает доменные типы, не DataModel —
/// преобразование в internal-маппере в Dal (паттерн RoomCategoryPlanMapper, ADR018).
/// </summary>
public interface IBudgetItemRepository
{
    /// <summary>Статьи бюджета проекта, отсортированные по UpdatedAt desc (последние обновлённые — вверху), tie-breaker — BudgetItemId desc.</summary>
    Task<IReadOnlyCollection<BudgetItemInfo>> GetBudgetItems(ProjectIdentification projectId);

    /// <inheritdoc cref="GetBudgetItems(ProjectIdentification)"/>
    Task<IReadOnlyCollection<BudgetItemInfo>> GetBudgetItemsByMaster(ProjectIdentification projectId, UserIdentification masterId);

    Task<IReadOnlyCollection<BudgetCategoryInfo>> GetCategories(ProjectIdentification projectId);

    /// <summary>Была ли фактическая трата (одобренный расход с заполненным фактом) с датой в полуинтервале [<paramref name="fromUtc"/>, <paramref name="toUtc"/>).</summary>
    Task<bool> HasActualExpensesInPeriod(ProjectIdentification projectId, DateTime fromUtc, DateTime toUtc);
}
