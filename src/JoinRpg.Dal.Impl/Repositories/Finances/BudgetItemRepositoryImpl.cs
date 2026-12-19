namespace JoinRpg.Dal.Impl.Repositories;

using LinqKit;

internal class BudgetItemRepositoryImpl(MyDbContext ctx) : GameRepositoryImplBase(ctx), IBudgetItemRepository
{
    public Task<bool> HasActualExpensesInPeriod(ProjectIdentification projectId, DateTime fromUtc, DateTime toUtc)
        => Ctx.Set<BudgetItem>().AsExpandable().AnyAsync(e =>
            e.ProjectId == projectId.Value
            && BudgetItemPredicates.ActualSpendingInPeriod(fromUtc, toUtc).Invoke(e));

    public async Task<IReadOnlyCollection<BudgetItemInfo>> GetBudgetItems(ProjectIdentification projectId, BudgetItemKind kind)
        => await MapBudgetItems(await Ctx.Set<BudgetItem>()
            .Where(e => e.ProjectId == projectId.Value && e.Kind == kind)
            .OrderByDescending(e => e.UpdatedAt)
            .ThenByDescending(e => e.BudgetItemId)
            .ToListAsync(), projectId);

    public async Task<IReadOnlyCollection<BudgetItemInfo>> GetBudgetItemsByMaster(ProjectIdentification projectId, UserIdentification masterId, BudgetItemKind kind)
        => await MapBudgetItems(await Ctx.Set<BudgetItem>()
            .Where(e => e.ProjectId == projectId.Value && e.MasterId == masterId.Value && e.Kind == kind)
            .OrderByDescending(e => e.UpdatedAt)
            .ThenByDescending(e => e.BudgetItemId)
            .ToListAsync(), projectId);

    public async Task<IReadOnlyCollection<BudgetCategoryInfo>> GetCategories(ProjectIdentification projectId, BudgetItemKind kind)
    {
        var rows = await Ctx.Set<BudgetCategory>()
            .Where(c => c.ProjectId == projectId.Value && c.Kind == kind)
            .Select(c => new
            {
                Category = c,
                // EXISTS-подзапрос: у категории есть привязанная статья того же вида не в состоянии Rejected
                HasActiveDirectExpenses = Ctx.Set<BudgetItem>().Any(e =>
                    e.ProjectId == c.ProjectId
                    && e.CategoryId == c.BudgetCategoryId
                    && e.Kind == c.Kind
                    && e.State != BudgetItemState.Rejected),
            })
            .ToListAsync();
        // Дерево одного вида замкнуто — предки категории того же вида (ADR033 §3), их имена есть в выборке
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
