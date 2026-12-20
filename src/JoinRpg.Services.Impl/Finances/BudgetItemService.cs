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
    public async Task<BudgetItemIdentification> CreateExpense(ProjectIdentification projectId, BudgetItemFields fields)
    {
        var projectInfo = await RequestMasterAccess(projectId);
        _ = projectInfo.RequestMasterAccess(fields.MasterId);
        fields.ValidateActualPair();

        var expense = await AddBudgetItem(
            projectInfo,
            BudgetItemKind.Expense,
            BudgetItemState.Proposed,
            fields);
        logger.LogInformation(
            "Создан расход {expenseId} в проекте {projectId}: {name}, мастер {masterId}",
            expense.BudgetItemId,
            projectId.Value,
            expense.Name,
            expense.MasterId);
        return new BudgetItemIdentification(projectId, expense.BudgetItemId);
    }

    public async Task<bool> EditExpense(BudgetItemIdentification expenseId, BudgetItemFields fields)
    {
        var projectInfo = await RequestMasterAccess(expenseId.ProjectId);
        var expense = await LoadBudgetItem(expenseId, BudgetItemKind.Expense);
        RequestOwnExpenseAccess(projectInfo, expense);
        fields.ValidateActualPair();

        if (HasMoneyAccess(projectInfo))
        {
            _ = projectInfo.RequestMasterAccess(fields.MasterId);
        }
        else if (fields.MasterId != new UserIdentification(expense.MasterId))
        {
            // Без прав на деньги расход нельзя переложить на другого мастера.
            throw NoMoneyAccess(projectInfo);
        }

        var category = await categoryResolver.ResolveCategoryPath(expenseId.ProjectId, fields.CategoryPath, BudgetItemKind.Expense);

        var previousPlannedCost = BudgetItemCost.Planned(expense.PlannedQuantity, expense.PlannedPrice);
        var newPlannedCost = fields.PlannedCost;
        // Правила сброса одобрения (см. SetExpenseActual) считаем до изменения расхода.
        // Факт-правило — только при реальной смене факта: та же пара, пересланная формой,
        // одобрение не сбрасывает; сверяем факт с результирующим (новым) планом.
        var planKeepsApproval = newPlannedCost <= previousPlannedCost;
        var actualChanged = expense.ActualQuantity != fields.ActualQuantity || expense.ActualPrice != fields.ActualPrice;
        var actualKeepsApproval = !actualChanged
            || fields.ActualCost is not { } newActualCost
            || ActualChangeKeepsApproval(
                newPlannedCost,
                BudgetItemCost.Actual(expense.ActualQuantity, expense.ActualPrice),
                newActualCost);

        ApplyFields(expense, category, fields);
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

    public async Task SetExpenseActual(BudgetItemIdentification expenseId, BudgetItemActual actual)
    {
        var projectInfo = await RequestMasterAccess(expenseId.ProjectId);
        var expense = await LoadBudgetItem(expenseId, BudgetItemKind.Expense);
        RequestOwnExpenseAccess(projectInfo, expense);

        var plannedCost = BudgetItemCost.Planned(expense.PlannedQuantity, expense.PlannedPrice);
        var previousActual = BudgetItemCost.Actual(expense.ActualQuantity, expense.ActualPrice);

        expense.ActualQuantity = actual.Quantity;
        expense.ActualPrice = actual.Price;
        expense.OccurredAt = actual.OccurredAt.ToDateTime(TimeOnly.MinValue);
        // Одобрение сохраняем, только если факт не вырос: не выше прежнего факта или не выше
        // плана (равенство плану допустимо). Иначе согласование требуется заново.
        expense.State = expense.State == BudgetItemState.Approved
            && ActualChangeKeepsApproval(plannedCost, previousActual, actual.Cost)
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

    public async Task ApproveExpense(BudgetItemIdentification expenseId, MarkdownString? comment)
        => await ChangeExpenseState(expenseId, BudgetItemState.Approved, comment);

    public async Task RejectExpense(BudgetItemIdentification expenseId, MarkdownString? comment)
        => await ChangeExpenseState(expenseId, BudgetItemState.Rejected, comment);

    public async Task<BudgetItemIdentification> CreateIncome(ProjectIdentification projectId, BudgetItemFields fields)
    {
        var projectInfo = await RequestMasterAccess(projectId);
        _ = projectInfo.RequestMasterAccess(fields.MasterId);
        if (!HasMoneyAccess(projectInfo) && fields.MasterId != currentUserAccessor.UserIdentification)
        {
            // Без прав на деньги доход можно записать только на себя (ADR033 §4).
            throw NoMoneyAccess(projectInfo);
        }
        fields.ValidateActualPair();

        // Доход согласования не проходит — сразу Approved (ADR033 §4).
        var income = await AddBudgetItem(
            projectInfo,
            BudgetItemKind.Income,
            BudgetItemState.Approved,
            fields);
        logger.LogInformation(
            "Создан доход {incomeId} в проекте {projectId}: {name}, мастер {masterId}",
            income.BudgetItemId,
            projectId.Value,
            income.Name,
            income.MasterId);
        return new BudgetItemIdentification(projectId, income.BudgetItemId);
    }

    public async Task EditIncome(BudgetItemIdentification incomeId, BudgetItemFields fields)
    {
        var projectInfo = await RequestMasterAccess(incomeId.ProjectId, Permission.CanManageMoney);
        var income = await LoadBudgetItem(incomeId, BudgetItemKind.Income);
        RequestNotDeleted(income);
        _ = projectInfo.RequestMasterAccess(fields.MasterId);
        fields.ValidateActualPair();

        var category = await categoryResolver.ResolveCategoryPath(incomeId.ProjectId, fields.CategoryPath, BudgetItemKind.Income);

        // Правил сброса одобрения у доходов нет — состояние не меняется (ADR033 §4).
        ApplyFields(income, category, fields);
        EntityAudit.MarkChanged(income, DateTime.UtcNow, currentUserAccessor.UserId);
        await unitOfWork.SaveChangesAsync();
        logger.LogInformation(
            "Изменён доход {incomeId} в проекте {projectId}: {name}",
            income.BudgetItemId,
            incomeId.ProjectId.Value,
            income.Name);
    }

    public async Task SetIncomeActual(BudgetItemIdentification incomeId, BudgetItemActual actual)
    {
        var projectInfo = await RequestMasterAccess(incomeId.ProjectId);
        var income = await LoadBudgetItem(incomeId, BudgetItemKind.Income);
        if (!HasMoneyAccess(projectInfo))
        {
            // Без прав на деньги — только мастер дохода и только пока факта нет: уже записанное
            // меняет лишь финансовый администратор (ADR033 §4). Автор прав не получает.
            var userId = currentUserAccessor.UserIdentificationOrDefault?.Value;
            if (userId is null || income.MasterId != userId.Value || income.ActualQuantity is not null)
            {
                throw NoMoneyAccess(projectInfo);
            }
        }
        RequestNotDeleted(income);

        income.ActualQuantity = actual.Quantity;
        income.ActualPrice = actual.Price;
        income.OccurredAt = actual.OccurredAt.ToDateTime(TimeOnly.MinValue);
        EntityAudit.MarkChanged(income, DateTime.UtcNow, currentUserAccessor.UserId);
        await unitOfWork.SaveChangesAsync();
        logger.LogInformation(
            "Записан факт дохода {incomeId} в проекте {projectId}: {actualQuantity} шт. по {actualPrice}",
            income.BudgetItemId,
            incomeId.ProjectId.Value,
            income.ActualQuantity,
            income.ActualPrice);
    }

    public async Task DeleteIncome(BudgetItemIdentification incomeId)
    {
        _ = await RequestMasterAccess(incomeId.ProjectId, Permission.CanManageMoney);
        var income = await LoadBudgetItem(incomeId, BudgetItemKind.Income);
        if (income.State == BudgetItemState.Rejected)
        {
            // Уже удалён — повторное удаление ничего не меняет и истории не пишет.
            return;
        }

        SetStateWithHistory(income, BudgetItemState.Rejected, comment: null);
        await unitOfWork.SaveChangesAsync();
        logger.LogInformation(
            "Доход {incomeId} в проекте {projectId} удалён пользователем {userId}",
            income.BudgetItemId,
            incomeId.ProjectId.Value,
            currentUserAccessor.UserId);
    }

    public async Task<IReadOnlyCollection<string>> LoadCategoryPathSuggestions(ProjectIdentification projectId, BudgetItemKind kind)
    {
        _ = await RequestMasterAccess(projectId);
        var allCategories = await budgetItemRepository.GetCategories(projectId, kind);
        var categoriesById = allCategories.ToDictionary(c => c.CategoryId.BudgetCategoryId);

        // Сначала категории с не отклонёнными статьями, потом все их предки; исключаем дубли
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

    private async Task<BudgetItem> AddBudgetItem(ProjectInfo projectInfo, BudgetItemKind kind, BudgetItemState state, BudgetItemFields fields)
    {
        var category = await categoryResolver.ResolveCategoryPath(projectInfo.ProjectId, fields.CategoryPath, kind);

        var item = new BudgetItem
        {
            ProjectId = projectInfo.ProjectId.Value,
            Kind = kind,
            State = state,
        };
        ApplyFields(item, category, fields);
        EntityAudit.MarkCreated(item, DateTime.UtcNow, currentUserAccessor.UserId);
        _ = unitOfWork.GetDbSet<BudgetItem>().Add(item);
        await unitOfWork.SaveChangesAsync();
        return item;
    }

    private static void ApplyFields(BudgetItem item, ResolvedCategory category, BudgetItemFields fields)
    {
        item.Name = fields.Name;
        item.Description = new MarkdownDbValue(fields.Description?.Value);
        item.MasterId = fields.MasterId.Value;
        item.CategoryId = category.LeafId;
        item.CategoryPathIds = category.PathIds;
        item.PlannedQuantity = fields.PlannedQuantity;
        item.PlannedPrice = fields.PlannedPrice;
        item.ActualQuantity = fields.ActualQuantity;
        item.ActualPrice = fields.ActualPrice;
        item.OccurredAt = fields.OccurredAt?.ToDateTime(TimeOnly.MinValue);
    }

    /// <summary>Удалённый (<see cref="BudgetItemState.Rejected"/>) доход не правится и не получает факт:
    /// восстановления нет, ошибочный доход вносят заново (ADR033 §4).</summary>
    private static void RequestNotDeleted(BudgetItem income)
    {
        if (income.State == BudgetItemState.Rejected)
        {
            throw new JoinValidationException("TODO[Localize]: доход удалён, изменить его нельзя — внесите доход заново");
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
        if (HasMoneyAccess(projectInfo))
        {
            return;
        }

        var userId = currentUserAccessor.UserIdentificationOrDefault?.Value;
        if (userId is null || (expense.MasterId != userId.Value && expense.CreatedById != userId.Value))
        {
            throw NoMoneyAccess(projectInfo);
        }
    }

    private bool HasMoneyAccess(ProjectInfo projectInfo)
        => projectInfo.HasMasterAccess(currentUserAccessor, Permission.CanManageMoney);

    private NoAccessToProjectException NoMoneyAccess(ProjectInfo projectInfo)
        => new(projectInfo, currentUserAccessor.UserIdentificationOrDefault?.Value, Permission.CanManageMoney);

    private async Task ChangeExpenseState(BudgetItemIdentification expenseId, BudgetItemState state, MarkdownString? comment)
    {
        _ = await RequestMasterAccess(expenseId.ProjectId, Permission.CanManageMoney);
        var expense = await LoadBudgetItem(expenseId, BudgetItemKind.Expense);

        SetStateWithHistory(expense, state, comment);
        await unitOfWork.SaveChangesAsync();
        logger.LogInformation(
            "Расход {expenseId} в проекте {projectId} переведён в состояние {state} пользователем {userId}",
            expense.BudgetItemId,
            expenseId.ProjectId.Value,
            state,
            currentUserAccessor.UserId);
    }

    /// <summary>Переводит статью в состояние и пишет запись истории <see cref="BudgetItemApproval"/>.</summary>
    private void SetStateWithHistory(BudgetItem item, BudgetItemState state, MarkdownString? comment)
    {
        var now = DateTime.UtcNow;
        item.State = state;
        EntityAudit.MarkChanged(item, now, currentUserAccessor.UserId);
        _ = unitOfWork.GetDbSet<BudgetItemApproval>().Add(new BudgetItemApproval
        {
            BudgetItemId = item.BudgetItemId,
            State = state,
            ApprovedById = currentUserAccessor.UserId,
            Timestamp = now,
            Comment = new MarkdownDbValue(comment?.Value),
        });
    }

    private async Task<ProjectInfo> RequestMasterAccess(ProjectIdentification projectId, Permission permission = Permission.None)
    {
        var projectInfo = await metadataRepository.GetProjectMetadata(projectId);
        _ = projectInfo.RequestMasterAccess(currentUserAccessor, permission);
        return projectInfo;
    }

    /// <summary>Загружает статью и проверяет её вид (ADR033 §2): статья другого вида для операции
    /// не существует — иначе доход, переданный в операцию расхода, ушёл бы по правилам сброса в Proposed.</summary>
    private async Task<BudgetItem> LoadBudgetItem(BudgetItemIdentification itemId, BudgetItemKind kind)
    {
        var item = await unitOfWork.GetDbSet<BudgetItem>()
            .SingleOrDefaultAsync(e => e.BudgetItemId == itemId.BudgetItemId && e.ProjectId == itemId.ProjectId.Value);
        return item is not null && item.Kind == kind
            ? item
            : throw new JoinRpgEntityNotFoundException([itemId.BudgetItemId], nameof(BudgetItem));
    }
}
