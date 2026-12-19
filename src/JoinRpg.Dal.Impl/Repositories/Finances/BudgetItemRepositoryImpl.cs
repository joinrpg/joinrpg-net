namespace JoinRpg.Dal.Impl.Repositories;

using LinqKit;

internal class BudgetItemRepositoryImpl(MyDbContext ctx) : GameRepositoryImplBase(ctx), IBudgetItemRepository
{
    public Task<bool> HasActualExpensesInPeriod(ProjectIdentification projectId, DateTime fromUtc, DateTime toUtc)
        => Ctx.Set<BudgetItem>().AsExpandable().AnyAsync(e =>
            e.ProjectId == projectId.Value
            && BudgetItemPredicates.ActualSpendingInPeriod(fromUtc, toUtc).Invoke(e));

    public async Task<IReadOnlyCollection<BudgetItemInfo>> GetBudgetItems(ProjectIdentification projectId)
        => await MapBudgetItems(await Ctx.Set<BudgetItem>()
            .Where(e => e.ProjectId == projectId.Value)
            .OrderByDescending(e => e.UpdatedAt)
            .ThenByDescending(e => e.BudgetItemId)
            .ToListAsync(), projectId);

    public async Task<IReadOnlyCollection<BudgetItemInfo>> GetBudgetItemsByMaster(ProjectIdentification projectId, UserIdentification masterId)
        => await MapBudgetItems(await Ctx.Set<BudgetItem>()
            .Where(e => e.ProjectId == projectId.Value && e.MasterId == masterId.Value)
            .OrderByDescending(e => e.UpdatedAt)
            .ThenByDescending(e => e.BudgetItemId)
            .ToListAsync(), projectId);

    public async Task<IReadOnlyCollection<BudgetCategoryInfo>> GetCategories(ProjectIdentification projectId)
    {
        var rows = await Ctx.Set<BudgetCategory>()
            .Where(c => c.ProjectId == projectId.Value)
            .Select(c => new
            {
                Category = c,
                // EXISTS-подзапрос: у категории есть привязанный расход не в состоянии Rejected
                HasActiveDirectExpenses = Ctx.Set<BudgetItem>().Any(e =>
                    e.ProjectId == c.ProjectId
                    && e.CategoryId == c.BudgetCategoryId
                    && e.State != BudgetItemState.Rejected),
            })
            .ToListAsync();
        var categoryNames = rows.ToDictionary(r => r.Category.BudgetCategoryId, r => r.Category.Name);
        return [.. rows.Select(r => BudgetItemMapper.MapCategory(r.Category, r.HasActiveDirectExpenses, categoryNames))];
    }

    private async Task<IReadOnlyCollection<BudgetItemInfo>> MapBudgetItems(List<BudgetItem> items, ProjectIdentification projectId)
    {
        var categoryNames = await Ctx.Set<BudgetCategory>()
            .Where(c => c.ProjectId == projectId.Value)
            .ToDictionaryAsync(c => c.BudgetCategoryId, c => c.Name);
        return [.. items.Select(e => BudgetItemMapper.Map(e, categoryNames))];
    }
}
