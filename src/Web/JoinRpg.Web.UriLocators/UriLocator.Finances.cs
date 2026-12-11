using JoinRpg.Web.Finances.Expenses;

namespace JoinRpg.Web.UriLocators;

public sealed partial class UriLocator : IExpensesUriLocator
{
    Uri IExpensesUriLocator.GetExpensesUri(ProjectIdentification projectId) => Link($"/{projectId.Value}/money/expenses");
}
