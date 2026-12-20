using JoinRpg.Data.Interfaces;
using JoinRpg.DataModel;
using JoinRpg.DomainTypes.Finances;

namespace JoinRpg.Services.Impl.Test.Fakes;

/// <summary>
/// Чтение категорий и статей бюджета поверх коллекции мока (ADR030, ADR033). Сервис использует
/// <see cref="GetCategories"/> — для find-or-create пути категории и подсказок путей
/// (флаг HasActiveDirectExpenses считается по привязанным статьям того же вида); <see cref="GetBudgetItems"/>
/// маппит статьи в доменные типы по образцу Dal-маппера (BudgetItemMapper). Как и Dal, оба метода
/// фильтруют по виду статьи; методы чтения по мастеру сознательно не поддержаны.
/// </summary>
internal sealed class FakeBudgetItemRepository(
    IReadOnlyCollection<BudgetCategory> categories,
    IReadOnlyCollection<BudgetItem>? expenses = null) : IBudgetItemRepository
{
    public Task<IReadOnlyCollection<BudgetCategoryInfo>> GetCategories(ProjectIdentification projectId, BudgetItemKind kind)
    {
        var projectCategories = categories.Where(c => c.ProjectId == projectId.Value && c.Kind == kind).ToArray();
        var names = projectCategories.ToDictionary(c => c.BudgetCategoryId, c => c.Name);
        var usedIds = (expenses ?? [])
            .Where(e => e.ProjectId == projectId.Value && e.Kind == kind && e.State != BudgetItemState.Rejected)
            .Select(e => e.CategoryId)
            .ToHashSet();
        return Task.FromResult<IReadOnlyCollection<BudgetCategoryInfo>>([.. projectCategories
            .Select(c => new BudgetCategoryInfo(
                new BudgetCategoryIdentification(projectId, c.BudgetCategoryId),
                c.Name,
                c.ParentCategoryId is { } parentId ? new BudgetCategoryIdentification(projectId, parentId) : null,
                c.IsActive,
                usedIds.Contains(c.BudgetCategoryId),
                FullPath: string.Join("\\", c.ParentCategoryIds.Select(id => names[id]).Append(c.Name)),
                c.Kind))]);
    }

    public Task<IReadOnlyCollection<BudgetItemInfo>> GetBudgetItems(ProjectIdentification projectId, BudgetItemKind kind)
    {
        var categoryNames = categories.ToDictionary(c => c.BudgetCategoryId, c => c.Name);
        return Task.FromResult<IReadOnlyCollection<BudgetItemInfo>>([.. (expenses ?? [])
            .Where(e => e.ProjectId == projectId.Value && e.Kind == kind)
            .Select(e => new BudgetItemInfo(
                e.GetId(),
                e.Name,
                e.Description,
                [.. e.CategoryPathIds.Select(id => new BudgetCategoryBriefInfo(
                    new BudgetCategoryIdentification(projectId, id),
                    categoryNames[id]))],
                e.PlannedQuantity,
                e.PlannedPrice,
                e.ActualQuantity,
                e.ActualPrice,
                e.OccurredAt is { } spentAt ? DateOnly.FromDateTime(spentAt) : null,
                e.State,
                new UserIdentification(e.MasterId),
                new UserIdentification(e.CreatedById),
                e.Kind))]);
    }

    public Task<IReadOnlyCollection<BudgetItemInfo>> GetBudgetItemsByMaster(ProjectIdentification projectId, UserIdentification masterId, BudgetItemKind kind)
        => throw new NotSupportedException();

    public Task<bool> HasActualExpensesInPeriod(ProjectIdentification projectId, DateTime fromUtc, DateTime toUtc)
        => throw new NotSupportedException();
}
