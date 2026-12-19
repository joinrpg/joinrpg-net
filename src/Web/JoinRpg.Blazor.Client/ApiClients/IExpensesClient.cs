using JoinRpg.DomainTypes.Finances;
using JoinRpg.Web.Finances.Expenses;

namespace JoinRpg.Blazor.Client.ApiClients;

/// <summary>
/// Расходы проекта (ADR030): список, «мои расходы», создание/правка, факт траты,
/// согласование. Права на конкретное действие проверяет сервер.
/// </summary>
public interface IExpensesClient
{
    Task<IReadOnlyList<ExpenseViewModel>> GetExpenses(ProjectIdentification projectId);

    /// <summary>Расходы мастера <paramref name="masterId"/> (мастера страницы «Мои деньги»); без него — текущего пользователя.</summary>
    Task<IReadOnlyList<ExpenseViewModel>> GetMyExpenses(ProjectIdentification projectId, UserIdentification? masterId = null);

    Task<IReadOnlyCollection<BudgetCategoryInfo>> GetCategories(ProjectIdentification projectId);

    /// <summary>Может ли текущий мастер одобрять и отклонять расходы — для кнопок на странице.</summary>
    Task<bool> CanManageMoney(ProjectIdentification projectId);

    /// <summary>Полные пути категорий для подсказок поля «Категория»: категории с не отклонёнными расходами и их предки.</summary>
    Task<IReadOnlyCollection<string>> GetCategoryPathSuggestions(ProjectIdentification projectId);

    /// <summary>Текущий пользователь — мастер по умолчанию в форме нового расхода.</summary>
    Task<UserIdentification> GetCurrentUser(ProjectIdentification projectId);

    Task<BudgetItemIdentification> CreateExpense(ProjectIdentification projectId, ExpenseEditViewModel model);

    Task EditExpense(BudgetItemIdentification expenseId, ExpenseEditViewModel model);

    Task SetExpenseActual(BudgetItemIdentification expenseId, ExpenseActualDto model);

    Task ApproveExpense(BudgetItemIdentification expenseId, string? comment);

    Task RejectExpense(BudgetItemIdentification expenseId, string? comment);
}

/// <summary>Фактическая трата по расходу — тело <c>POST webapi/{projectId}/expenses/SetActual</c>: серверный
/// контроллер принимает этот же тип и перекладывает его в доменный <c>BudgetItemActual</c>. JSON-имена полей
/// (<c>actualQuantity</c>, <c>actualPrice</c>, <c>spentAt</c>) — контракт webapi.</summary>
public sealed record ExpenseActualDto(int ActualQuantity, decimal ActualPrice, DateOnly SpentAt);
