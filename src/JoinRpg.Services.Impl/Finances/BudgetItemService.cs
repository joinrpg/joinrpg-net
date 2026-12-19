using System.Data.Entity;
using JoinRpg.Data.Write.Interfaces;
using JoinRpg.DataModel;
using JoinRpg.Domain;
using JoinRpg.DomainTypes.Finances;

namespace JoinRpg.Services.Impl.Finances;

internal class BudgetItemService(
    IUnitOfWork unitOfWork,
    IProjectMetadataRepository metadataRepository,
    ICurrentUserAccessor currentUserAccessor,
    IBudgetItemRepository budgetItemRepository,
    BudgetCategoryResolver categoryResolver,
    ILogger<BudgetItemService> logger) : IBudgetItemService
{
    public async Task<BudgetItemIdentification> CreateExpense(ProjectIdentification projectId, CreateExpenseRequest request)
    {
        var projectInfo = await RequestMasterAccess(projectId);
        _ = projectInfo.RequestMasterAccess(request.MasterId);
        ValidateActualPair(request.ActualQuantity, request.ActualPrice);

        var category = await categoryResolver.ResolveCategoryPath(projectInfo.ProjectId, request.CategoryPath);

        var now = DateTime.UtcNow;
        var expense = new BudgetItem
        {
            ProjectId = projectInfo.ProjectId.Value,
            Name = request.Name,
            Description = new MarkdownDbValue(request.Description?.Value),
            MasterId = request.MasterId.Value,
            CategoryId = category.LeafId,
            CategoryPathIds = category.PathIds,
            PlannedQuantity = request.PlannedQuantity,
            PlannedPrice = request.PlannedPrice,
            ActualQuantity = request.ActualQuantity,
            ActualPrice = request.ActualPrice,
            OccurredAt = request.OccurredAt?.ToDateTime(TimeOnly.MinValue),
            State = BudgetItemState.Proposed,
        };
        EntityAudit.MarkCreated(expense, now, currentUserAccessor.UserId);
        _ = unitOfWork.GetDbSet<BudgetItem>().Add(expense);
        await unitOfWork.SaveChangesAsync();
        logger.LogInformation(
            "Создан расход {expenseId} в проекте {projectId}: {name}, мастер {masterId}",
            expense.BudgetItemId,
            projectId.Value,
            expense.Name,
            expense.MasterId);
        return new BudgetItemIdentification(projectId, expense.BudgetItemId);
    }

    public async Task<bool> EditExpense(BudgetItemIdentification expenseId, EditExpenseRequest request)
    {
        var projectInfo = await RequestMasterAccess(expenseId.ProjectId);
        var expense = await LoadExpense(expenseId);
        RequestOwnExpenseAccess(projectInfo, expense);
        ValidateActualPair(request.ActualQuantity, request.ActualPrice);

        if (projectInfo.HasMasterAccess(currentUserAccessor, Permission.CanManageMoney))
        {
            _ = projectInfo.RequestMasterAccess(request.MasterId);
        }
        else if (request.MasterId != new UserIdentification(expense.MasterId))
        {
            // Без прав на деньги расход нельзя переложить на другого мастера.
            throw new NoAccessToProjectException(projectInfo, currentUserAccessor.UserIdentificationOrDefault?.Value, Permission.CanManageMoney);
        }

        var category = await categoryResolver.ResolveCategoryPath(expenseId.ProjectId, request.CategoryPath);

        var previousPlannedCost = BudgetItemCost.Planned(expense.PlannedQuantity, expense.PlannedPrice);
        var newPlannedCost = BudgetItemCost.Planned(request.PlannedQuantity, request.PlannedPrice);
        // Правила сброса одобрения (см. SetExpenseActual) считаем до изменения расхода.
        // Факт-правило — только при реальной смене факта: та же пара, пересланная формой,
        // одобрение не сбрасывает; сверяем факт с результирующим (новым) планом.
        var planKeepsApproval = newPlannedCost <= previousPlannedCost;
        var actualChanged = expense.ActualQuantity != request.ActualQuantity || expense.ActualPrice != request.ActualPrice;
        var actualKeepsApproval = !actualChanged
            || request.ActualQuantity is null
            || ActualChangeKeepsApproval(
                newPlannedCost,
                BudgetItemCost.Actual(expense.ActualQuantity, expense.ActualPrice),
                BudgetItemCost.Planned(request.ActualQuantity.Value, request.ActualPrice.Value));

        expense.Name = request.Name;
        expense.Description = new MarkdownDbValue(request.Description?.Value);
        expense.MasterId = request.MasterId.Value;
        expense.CategoryId = category.LeafId;
        expense.CategoryPathIds = category.PathIds;
        expense.PlannedQuantity = request.PlannedQuantity;
        expense.PlannedPrice = request.PlannedPrice;
        expense.ActualQuantity = request.ActualQuantity;
        expense.ActualPrice = request.ActualPrice;
        expense.OccurredAt = request.OccurredAt?.ToDateTime(TimeOnly.MinValue);
        // Одобрение сохраняем, только если не вырос ни план, ни факт (правила #6180):
        // равенство допустимо, сброс — только при росте выше прежнего уровня или плана.
        var wasApproved = expense.State == BudgetItemState.Approved;
        expense.State = wasApproved && planKeepsApproval && actualKeepsApproval
            ? BudgetItemState.Approved
            : BudgetItemState.Proposed;
        EntityAudit.MarkChanged(expense, DateTime.UtcNow, currentUserAccessor.UserId);
        await unitOfWork.SaveChangesAsync();
        logger.LogInformation(
            "Изменён расход {expenseId} в проекте {projectId}: {name}",
            expense.BudgetItemId,
            expenseId.ProjectId.Value,
            expense.Name);
        // Сообщаем вызывающему коду, что в этой правке одобрение сброшено (Approved → Proposed)
        return wasApproved && !(planKeepsApproval && actualKeepsApproval);
    }

    public async Task SetExpenseActual(BudgetItemIdentification expenseId, ExpenseActualRequest request)
    {
        var projectInfo = await RequestMasterAccess(expenseId.ProjectId);
        var expense = await LoadExpense(expenseId);
        RequestOwnExpenseAccess(projectInfo, expense);

        var plannedCost = BudgetItemCost.Planned(expense.PlannedQuantity, expense.PlannedPrice);
        var previousActual = BudgetItemCost.Actual(expense.ActualQuantity, expense.ActualPrice);
        var newCost = BudgetItemCost.Planned(request.ActualQuantity, request.ActualPrice);

        expense.ActualQuantity = request.ActualQuantity;
        expense.ActualPrice = request.ActualPrice;
        expense.OccurredAt = request.OccurredAt.ToDateTime(TimeOnly.MinValue);
        // Одобрение сохраняем, только если факт не вырос: не выше прежнего факта или не выше
        // плана (равенство плану допустимо). Иначе согласование требуется заново.
        expense.State = expense.State == BudgetItemState.Approved
            && ActualChangeKeepsApproval(plannedCost, previousActual, newCost)
            ? BudgetItemState.Approved
            : BudgetItemState.Proposed;
        EntityAudit.MarkChanged(expense, DateTime.UtcNow, currentUserAccessor.UserId);
        await unitOfWork.SaveChangesAsync();
        logger.LogInformation(
            "Записан факт расхода {expenseId} в проекте {projectId}: {actualQuantity} шт. по {actualPrice}",
            expense.BudgetItemId,
            expenseId.ProjectId.Value,
            expense.ActualQuantity,
            expense.ActualPrice);
    }

    /// <summary>Факт задаётся только парой «количество + цена»: оба поля или ни одного.</summary>
    private static void ValidateActualPair(int? actualQuantity, decimal? actualPrice)
    {
        if ((actualQuantity is null) != (actualPrice is null))
        {
            throw new JoinValidationException("TODO[Localize]: факт расхода задаётся парой — укажите и количество, и цену, или ни одного из них");
        }
    }

    /// <summary>Правило согласования факта: одобрение сохраняется, если факт не вырос — не выше
    /// плана (равенство плану допустимо) или не выше прежнего факта. Сброс — только когда факт
    /// вырос и оказался выше плана. Применяется только если факт реально изменился.</summary>
    private static bool ActualChangeKeepsApproval(decimal plannedCost, decimal? previousActualCost, decimal newActualCost)
        => newActualCost <= plannedCost || (previousActualCost is { } previous && newActualCost <= previous);

    /// <summary>Мастер без <see cref="Permission.CanManageMoney"/> может править только свои
    /// расходы (понёс сам) или созданные собой.</summary>
    private void RequestOwnExpenseAccess(ProjectInfo projectInfo, BudgetItem expense)
    {
        if (projectInfo.HasMasterAccess(currentUserAccessor, Permission.CanManageMoney))
        {
            return;
        }

        var userId = currentUserAccessor.UserIdentificationOrDefault?.Value;
        if (userId is null || (expense.MasterId != userId.Value && expense.CreatedById != userId.Value))
        {
            throw new NoAccessToProjectException(projectInfo, userId, Permission.CanManageMoney);
        }
    }

    public async Task ApproveExpense(BudgetItemIdentification expenseId, MarkdownString? comment)
        => await ChangeState(expenseId, BudgetItemState.Approved, comment);

    public async Task RejectExpense(BudgetItemIdentification expenseId, MarkdownString? comment)
        => await ChangeState(expenseId, BudgetItemState.Rejected, comment);

    public async Task<IReadOnlyCollection<string>> LoadCategoryPathSuggestions(ProjectIdentification projectId)
    {
        _ = await RequestMasterAccess(projectId);
        var allCategories = await budgetItemRepository.GetCategories(projectId);
        var categoriesById = allCategories.ToDictionary(c => c.CategoryId.BudgetCategoryId);

        // Сначала категории с не отклонёнными расходами, потом все их предки; исключаем дубли
        // по id — категория может попасть и самостоятельно, и как родитель другой попавшей.
        var suitableCategoryIds = new HashSet<int>();
        foreach (var category in allCategories.Where(c => c.HasActiveDirectExpenses))
        {
            for (BudgetCategoryInfo? current = category; current is not null;
                current = current.ParentCategoryId is { } parent ? categoriesById[parent.BudgetCategoryId] : null)
            {
                _ = suitableCategoryIds.Add(current.CategoryId.BudgetCategoryId);
            }
        }

        return suitableCategoryIds
            .Select(id => categoriesById[id].FullPath)
            .Distinct(StringComparer.InvariantCultureIgnoreCase)
            .OrderBy(path => path, StringComparer.InvariantCulture)
            .ToArray();
    }

    private async Task ChangeState(BudgetItemIdentification expenseId, BudgetItemState state, MarkdownString? comment)
    {
        _ = await RequestMasterAccess(expenseId.ProjectId, Permission.CanManageMoney);
        var expense = await LoadExpense(expenseId);
        var now = DateTime.UtcNow;

        expense.State = state;
        EntityAudit.MarkChanged(expense, now, currentUserAccessor.UserId);
        _ = unitOfWork.GetDbSet<BudgetItemApproval>().Add(new BudgetItemApproval
        {
            BudgetItemId = expense.BudgetItemId,
            State = state,
            ApprovedById = currentUserAccessor.UserId,
            Timestamp = now,
            Comment = new MarkdownDbValue(comment?.Value),
        });
        await unitOfWork.SaveChangesAsync();
        logger.LogInformation(
            "Расход {expenseId} в проекте {projectId} переведён в состояние {state} пользователем {userId}",
            expense.BudgetItemId,
            expenseId.ProjectId.Value,
            state,
            currentUserAccessor.UserId);
    }

    private async Task<ProjectInfo> RequestMasterAccess(ProjectIdentification projectId, Permission permission = Permission.None)
    {
        var projectInfo = await metadataRepository.GetProjectMetadata(projectId);
        _ = projectInfo.RequestMasterAccess(currentUserAccessor, permission);
        return projectInfo;
    }

    private async Task<BudgetItem> LoadExpense(BudgetItemIdentification expenseId)
    {
        var expense = await unitOfWork.GetDbSet<BudgetItem>()
            .SingleOrDefaultAsync(e => e.BudgetItemId == expenseId.BudgetItemId && e.ProjectId == expenseId.ProjectId.Value);
        return expense ?? throw new JoinRpgEntityNotFoundException([expenseId.BudgetItemId], nameof(BudgetItem));
    }
}
