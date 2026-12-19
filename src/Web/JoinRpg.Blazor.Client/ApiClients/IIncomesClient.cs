using JoinRpg.DomainTypes.Finances;
using JoinRpg.Web.Finances.BudgetItems;
using JoinRpg.Web.Finances.Incomes;

namespace JoinRpg.Blazor.Client.ApiClients;

/// <summary>
/// Прочие доходы проекта (ADR033): список, «мои доходы», создание/правка, факт («Получил»),
/// мягкое удаление. Права на конкретное действие проверяет сервер.
/// </summary>
public interface IIncomesClient
{
    Task<IReadOnlyList<BudgetItemViewModel>> GetIncomes(ProjectIdentification projectId);

    /// <summary>
    /// Доходы, деньги по которым на руках у мастера <paramref name="masterId"/> (мастера страницы «Мои деньги»);
    /// без него — у текущего пользователя.
    /// </summary>
    Task<IReadOnlyList<BudgetItemViewModel>> GetMyIncomes(ProjectIdentification projectId, UserIdentification? masterId = null);

    /// <summary>Полные пути категорий доходов для подсказок поля «Категория».</summary>
    Task<IReadOnlyCollection<string>> GetCategoryPathSuggestions(ProjectIdentification projectId);

    Task<BudgetItemIdentification> CreateIncome(ProjectIdentification projectId, BudgetItemEditViewModel model);

    Task EditIncome(BudgetItemIdentification incomeId, BudgetItemEditViewModel model);

    /// <summary>«Получил»: записать факт дохода.</summary>
    Task SetIncomeActual(BudgetItemIdentification incomeId, IncomeActualDto model);

    /// <summary>Мягко удалить доход.</summary>
    Task DeleteIncome(BudgetItemIdentification incomeId);
}
