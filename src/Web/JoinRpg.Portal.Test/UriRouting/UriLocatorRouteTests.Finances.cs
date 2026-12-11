using JoinRpg.Web.Finances.Expenses;
using static JoinRpg.Portal.Test.UriRouting.LocatorTestIds;

namespace JoinRpg.Portal.Test.UriRouting;

public partial class UriLocatorRouteTests
{
    private static readonly LocatorCase[] ExpensesCases =
    [
        Case<IExpensesUriLocator>(l => l.GetExpensesUri(ProjectId),
            ExpectedEndpoint.PageAt("/GamePages/Expenses"),
            new { projectId = 1620 }),
    ];
}
