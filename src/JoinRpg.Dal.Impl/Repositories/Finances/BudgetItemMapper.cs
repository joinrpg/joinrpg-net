namespace JoinRpg.Dal.Impl.Repositories;

/// <summary>
/// Чистое преобразование DataModel → доменные типы статей бюджета (ADR030, ADR033), паттерн
/// RoomCategoryPlanMapper (ADR018): вынесено из репозитория, чтобы покрываться
/// юнит-тестами без базы.
/// </summary>
internal static class BudgetItemMapper
{
    public static BudgetItemInfo Map(BudgetItem item, IReadOnlyDictionary<int, string> categoryNames)
        => new(
            item.GetId(),
            item.Name,
            item.Description,
            [.. item.CategoryPathIds.Select(id => new BudgetCategoryBriefInfo(
                new BudgetCategoryIdentification(new ProjectIdentification(item.ProjectId), id),
                categoryNames[id]))],
            item.PlannedQuantity,
            item.PlannedPrice,
            item.ActualQuantity,
            item.ActualPrice,
            item.OccurredAt is { } occurredAt ? DateOnly.FromDateTime(occurredAt) : null,
            item.State,
            new UserIdentification(item.MasterId),
            new UserIdentification(item.CreatedById),
            item.Kind);

    /// <summary>Маппит категорию с флагом активных расходов и полным путем от корня
    /// (по снапшоту <see cref="BudgetCategory.ParentCategoryIds"/>, как BudgetCategoryResolver).</summary>
    public static BudgetCategoryInfo MapCategory(
        BudgetCategory category,
        bool hasActiveDirectExpenses,
        IReadOnlyDictionary<int, string> categoryNames)
        => new(
            category.GetId(),
            category.Name,
            category.ParentCategoryId is { } parentId
                ? new BudgetCategoryIdentification(new ProjectIdentification(category.ProjectId), parentId)
                : null,
            category.IsActive,
            hasActiveDirectExpenses,
            FullPath: string.Join("\\", category.ParentCategoryIds.Select(id => categoryNames[id]).Append(category.Name)),
            category.Kind);
}
