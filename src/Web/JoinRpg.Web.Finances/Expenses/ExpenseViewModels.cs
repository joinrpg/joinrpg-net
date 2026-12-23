namespace JoinRpg.Web.Finances.Expenses;

/// <summary>Мастер для выбора в форме расхода: идентификатор и отображаемое имя.</summary>
public record ExpenseMasterViewModel(
    UserIdentification MasterId,
    string Name);

/// <summary>Фактическая трата по расходу — тело <c>/webapi/{projectId}/expenses/setactual</c>.
/// Дата в JSON — <c>spentAt</c> (контракт с WASM-клиентом); доменный <c>BudgetItemActual</c>
/// собирает из неё контроллер.</summary>
public sealed record ExpenseActualDto(int ActualQuantity, decimal ActualPrice, DateOnly SpentAt);
