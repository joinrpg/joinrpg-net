using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Finances;
using JoinRpg.DomainTypes.ProjectMetadata.Payments;
using JoinRpg.Portal.Controllers;
using JoinRpg.Web.Finances.Expenses;
using JoinRpg.Web.ProjectMasterTools.Finance;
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

    private static readonly LocatorCase[] FinanceEntityLinkCases =
    [
        Case<IUriLocator<FinanceOperationIdentification>>(
            l => l.GetUri(new FinanceOperationIdentification(new ClaimIdentification(ProjectId, 4242), 31337)),
            ExpectedEndpoint.ActionOf<DiscussionRedirectController>(nameof(DiscussionRedirectController.ToFinanceOperation)),
            new { projectId = 1620, financeOperationId = 31337 }),
        Case<IUriLocator<MoneyTransferIdentification>>(l => l.GetUri(new MoneyTransferIdentification(ProjectId, 55)),
            ExpectedEndpoint.ActionOf<FinancesController>(nameof(FinancesController.MoneySummary)),
            new { projectId = 1620 }),
        Case<IUriLocator<PaymentTypeIdentification>>(l => l.GetUri(new PaymentTypeIdentification(ProjectId, 12)),
            ExpectedEndpoint.ActionOf<FinancesController>(nameof(FinancesController.Setup)),
            new { projectId = 1620 },
            fragment: $"#{FinancePaymentTypesPanel.AnchorId}"),
        Case<IUriLocator<ExpenseIdentification>>(l => l.GetUri(new ExpenseIdentification(ProjectId, 8)),
            ExpectedEndpoint.PageAt("/GamePages/Expenses"),
            new { projectId = 1620 }),
        Case<IUriLocator<ExpenseCategoryIdentification>>(l => l.GetUri(new ExpenseCategoryIdentification(ProjectId, 9)),
            ExpectedEndpoint.PageAt("/GamePages/Expenses"),
            new { projectId = 1620 }),
    ];
}
