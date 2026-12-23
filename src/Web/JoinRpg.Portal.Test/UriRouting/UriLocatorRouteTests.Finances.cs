using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Finances;
using JoinRpg.DomainTypes.ProjectMetadata.Payments;
using JoinRpg.Portal.Controllers;
using JoinRpg.Portal.Controllers.Money;
using JoinRpg.Web.Finances.Expenses;
using JoinRpg.Web.Finances.Incomes;
using JoinRpg.Web.Finances.Payments;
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

    private static readonly LocatorCase[] IncomesCases =
    [
        Case<IIncomesUriLocator>(l => l.GetIncomesUri(ProjectId),
            ExpectedEndpoint.PageAt("/GamePages/Incomes"),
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
        Case<IUriLocator<BudgetItemIdentification>>(l => l.GetUri(new BudgetItemIdentification(ProjectId, 8)),
            ExpectedEndpoint.PageAt("/GamePages/Expenses"),
            new { projectId = 1620 }),
        Case<IUriLocator<BudgetCategoryIdentification>>(l => l.GetUri(new BudgetCategoryIdentification(ProjectId, 9)),
            ExpectedEndpoint.PageAt("/GamePages/Expenses"),
            new { projectId = 1620 }),
    ];

    // Адреса возврата из банка: банк возвращает и GET, и POST — у обоих action'ов одно имя.
    private static readonly LocatorCase[] ClaimPaymentCases =
    [
        Case<IClaimPaymentUriLocator>(l => l.GetPaymentSuccessUri(new ClaimIdentification(ProjectId, 4242)),
            ExpectedEndpoint.ActionOf<PaymentsController>(nameof(PaymentsController.ClaimPaymentSuccess)),
            new { projectId = 1620, claimId = 4242 },
            variant: "GET"),
        Case<IClaimPaymentUriLocator>(l => l.GetPaymentSuccessUri(new ClaimIdentification(ProjectId, 4242)),
            ExpectedEndpoint.ActionOf<PaymentsController>(nameof(PaymentsController.ClaimPaymentSuccess)),
            new { projectId = 1620, claimId = 4242 },
            variant: "POST",
            method: HttpMethod.Post),
        Case<IClaimPaymentUriLocator>(l => l.GetPaymentFailUri(new ClaimIdentification(ProjectId, 4242)),
            ExpectedEndpoint.ActionOf<PaymentsController>(nameof(PaymentsController.ClaimPaymentFail)),
            new { projectId = 1620, claimId = 4242 },
            variant: "GET"),
        Case<IClaimPaymentUriLocator>(l => l.GetPaymentFailUri(new ClaimIdentification(ProjectId, 4242)),
            ExpectedEndpoint.ActionOf<PaymentsController>(nameof(PaymentsController.ClaimPaymentFail)),
            new { projectId = 1620, claimId = 4242 },
            variant: "POST",
            method: HttpMethod.Post),
        Case<IClaimPaymentUriLocator>(
            l => l.GetUpdatePaymentUri(new FinanceOperationIdentification(new ClaimIdentification(ProjectId, 4242), 31337)),
            ExpectedEndpoint.ActionOf<PaymentsController>(nameof(PaymentsController.UpdateClaimPayment)),
            new { projectId = 1620, claimId = 4242, orderId = 31337 }),
    ];
}
