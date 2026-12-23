using JoinRpg.DomainTypes.Finances;
using JoinRpg.Web.Finances.BudgetItems;
using JoinRpg.Web.Finances.Expenses;

namespace JoinRpg.Blazor.Client.ApiClients;

/// <summary>
/// Расходы проекта (ADR030): список, «мои расходы», создание/правка, факт траты,
/// согласование. Права на конкретное действие проверяет сервер.
/// </summary>
public interface IExpensesClient
{
    Task<IReadOnlyList<BudgetItemViewModel>> GetExpenses(ProjectIdentification projectId);

    /// <summary>Расходы мастера <paramref name="masterId"/> (мастера страницы «Мои деньги»); без него — текущего пользователя.</summary>
    Task<IReadOnlyList<BudgetItemViewModel>> GetMyExpenses(ProjectIdentification projectId, UserIdentification? masterId = null);

    Task<IReadOnlyCollection<BudgetCategoryInfo>> GetCategories(ProjectIdentification projectId);

    /// <summary>Полные пути категорий для подсказок поля «Категория»: категории с не отклонёнными расходами и их предки.</summary>
    Task<IReadOnlyCollection<string>> GetCategoryPathSuggestions(ProjectIdentification projectId);

    Task<BudgetItemIdentification> CreateExpense(ProjectIdentification projectId, BudgetItemEditViewModel model);

    Task EditExpense(BudgetItemIdentification expenseId, BudgetItemEditViewModel model);

    Task SetExpenseActual(BudgetItemIdentification expenseId, ExpenseActualDto model);

    Task ApproveExpense(BudgetItemIdentification expenseId, string? comment);

    Task RejectExpense(BudgetItemIdentification expenseId, string? comment);
}
