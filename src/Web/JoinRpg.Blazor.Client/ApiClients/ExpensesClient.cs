using JoinRpg.DomainTypes.Finances;
using JoinRpg.Web.Finances.BudgetItems;
using JoinRpg.Web.Finances.Expenses;

namespace JoinRpg.Blazor.Client.ApiClients;

public class ExpensesClient(HttpClient httpClient, CsrfTokenProvider csrfTokenProvider) : IExpensesClient
{
    public async Task<IReadOnlyList<BudgetItemViewModel>> GetExpenses(ProjectIdentification projectId)
        => await (await httpClient.GetAsync($"webapi/{projectId.Value}/expenses/list"))
            .ReadFromJsonOrThrowProblem<IReadOnlyList<BudgetItemViewModel>>();

    public async Task<IReadOnlyList<BudgetItemViewModel>> GetMyExpenses(ProjectIdentification projectId, UserIdentification? masterId = null)
        => await (await httpClient.GetAsync(masterId is null
                ? $"webapi/{projectId.Value}/expenses/my"
                : $"webapi/{projectId.Value}/expenses/my?masterId={masterId.Value}"))
            .ReadFromJsonOrThrowProblem<IReadOnlyList<BudgetItemViewModel>>();

    public async Task<IReadOnlyCollection<BudgetCategoryInfo>> GetCategories(ProjectIdentification projectId)
        => await (await httpClient.GetAsync($"webapi/{projectId.Value}/expense-categories"))
            .ReadFromJsonOrThrowProblem<IReadOnlyCollection<BudgetCategoryInfo>>();

    public async Task<IReadOnlyCollection<string>> GetCategoryPathSuggestions(ProjectIdentification projectId)
        => await (await httpClient.GetAsync($"webapi/{projectId.Value}/expenses/categorypathsuggestions"))
            .ReadFromJsonOrThrowProblem<IReadOnlyCollection<string>>();

    public async Task<BudgetItemIdentification> CreateExpense(ProjectIdentification projectId, BudgetItemEditViewModel model)
        => await Post(
            $"webapi/{projectId.Value}/expenses/create",
            model,
            response => response.ReadFromJsonOrThrowProblem<BudgetItemIdentification>());

    public async Task EditExpense(BudgetItemIdentification expenseId, BudgetItemEditViewModel model)
        => await Post($"webapi/{expenseId.ProjectId.Value}/expenses/edit?expenseId={expenseId.BudgetItemId}", model, EnsureSuccess);

    public async Task SetExpenseActual(BudgetItemIdentification expenseId, ExpenseActualDto model)
        => await Post($"webapi/{expenseId.ProjectId.Value}/expenses/setactual?expenseId={expenseId.BudgetItemId}", model, EnsureSuccess);

    public async Task ApproveExpense(BudgetItemIdentification expenseId, string? comment)
        => await Post($"webapi/{expenseId.ProjectId.Value}/expenses/approve?expenseId={expenseId.BudgetItemId}", new { Comment = comment }, EnsureSuccess);

    public async Task RejectExpense(BudgetItemIdentification expenseId, string? comment)
        => await Post($"webapi/{expenseId.ProjectId.Value}/expenses/reject?expenseId={expenseId.BudgetItemId}", new { Comment = comment }, EnsureSuccess);

    private static async Task<bool> EnsureSuccess(HttpResponseMessage response)
    {
        await response.EnsureSuccessOrThrowProblem();
        return true;
    }

    private async Task<TResult> Post<TResult>(string url, object? body, Func<HttpResponseMessage, Task<TResult>> read)
    {
        await csrfTokenProvider.SetCsrfToken(httpClient);
        var response = await httpClient.PostAsJsonAsync(url, body);
        return await read(response);
    }
}
