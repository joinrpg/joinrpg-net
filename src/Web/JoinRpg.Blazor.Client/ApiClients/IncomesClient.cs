using JoinRpg.DomainTypes.Finances;
using JoinRpg.Web.Finances.BudgetItems;
using JoinRpg.Web.Finances.Incomes;

namespace JoinRpg.Blazor.Client.ApiClients;

public class IncomesClient(HttpClient httpClient, CsrfTokenProvider csrfTokenProvider) : IIncomesClient
{
    public async Task<IReadOnlyList<BudgetItemViewModel>> GetIncomes(ProjectIdentification projectId)
        => await (await httpClient.GetAsync($"webapi/{projectId.Value}/incomes/list"))
            .ReadFromJsonOrThrowProblem<IReadOnlyList<BudgetItemViewModel>>();

    public async Task<IReadOnlyList<BudgetItemViewModel>> GetMyIncomes(ProjectIdentification projectId, UserIdentification? masterId = null)
        => await (await httpClient.GetAsync(masterId is null
                ? $"webapi/{projectId.Value}/incomes/my"
                : $"webapi/{projectId.Value}/incomes/my?masterId={masterId.Value}"))
            .ReadFromJsonOrThrowProblem<IReadOnlyList<BudgetItemViewModel>>();

    public async Task<IReadOnlyCollection<string>> GetCategoryPathSuggestions(ProjectIdentification projectId)
        => await (await httpClient.GetAsync($"webapi/{projectId.Value}/incomes/categorypathsuggestions"))
            .ReadFromJsonOrThrowProblem<IReadOnlyCollection<string>>();

    public async Task<BudgetItemIdentification> CreateIncome(ProjectIdentification projectId, BudgetItemEditViewModel model)
        => await Post(
            $"webapi/{projectId.Value}/incomes/create",
            model,
            response => response.ReadFromJsonOrThrowProblem<BudgetItemIdentification>());

    public async Task EditIncome(BudgetItemIdentification incomeId, BudgetItemEditViewModel model)
        => await Post($"webapi/{incomeId.ProjectId.Value}/incomes/edit?incomeId={incomeId.BudgetItemId}", model, EnsureSuccess);

    public async Task SetIncomeActual(BudgetItemIdentification incomeId, IncomeActualDto model)
        => await Post($"webapi/{incomeId.ProjectId.Value}/incomes/setactual?incomeId={incomeId.BudgetItemId}", model, EnsureSuccess);

    public async Task DeleteIncome(BudgetItemIdentification incomeId)
        => await Post($"webapi/{incomeId.ProjectId.Value}/incomes/delete?incomeId={incomeId.BudgetItemId}", body: null, EnsureSuccess);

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
