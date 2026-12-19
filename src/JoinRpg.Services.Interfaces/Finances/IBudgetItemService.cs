namespace JoinRpg.Services.Interfaces;

/// <summary>
/// CRUD и согласование расходов проекта (ADR030). Создавать может любой мастер; править — любой
/// мастер свои расходы или созданные им; одобрять/отклонять — только с <see cref="Permission.CanManageMoney"/>.
/// </summary>
public interface IBudgetItemService
{
    Task<BudgetItemIdentification> CreateExpense(ProjectIdentification projectId, CreateExpenseRequest request);

    /// <summary>Правит расход. Возвращает true, если в этой правке одобрение сброшено
    /// (переход Approved → Proposed) — вызывающий код может восстановить его, если у
    /// редактирующего есть <see cref="Permission.CanManageMoney"/>.</summary>
    Task<bool> EditExpense(BudgetItemIdentification expenseId, EditExpenseRequest request);

    Task SetExpenseActual(BudgetItemIdentification expenseId, ExpenseActualRequest request);

    Task ApproveExpense(BudgetItemIdentification expenseId, MarkdownString? comment);

    Task RejectExpense(BudgetItemIdentification expenseId, MarkdownString? comment);

    /// <summary>
    /// Полные пути категорий для подсказок поля «Категория»: категории с хотя бы одним
    /// не отклонённым расходом плюс все их предки (промежуточные уровни тоже выбираемы),
    /// без дублей, по алфавиту.
    /// </summary>
    Task<IReadOnlyCollection<string>> LoadCategoryPathSuggestions(ProjectIdentification projectId);
}
