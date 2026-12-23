using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DomainTypes.Finances;
using JoinRpg.DomainTypes.ProjectMetadata.Payments;
using JoinRpg.Web.Finances.Expenses;
using JoinRpg.Web.Finances.Incomes;
using JoinRpg.Web.Finances.Payments;
using JoinRpg.Web.ProjectMasterTools.Finance;

namespace JoinRpg.Web.UriLocators;

public sealed partial class UriLocator :
    IExpensesUriLocator,
    IIncomesUriLocator,
    IClaimPaymentUriLocator,
    IUriLocator<FinanceOperationIdentification>,
    IUriLocator<MoneyTransferIdentification>,
    IUriLocator<PaymentTypeIdentification>,
    IUriLocator<BudgetItemIdentification>,
    IUriLocator<BudgetCategoryIdentification>
{
    Uri IExpensesUriLocator.GetExpensesUri(ProjectIdentification projectId) => ExpensesUri(projectId);

    Uri IIncomesUriLocator.GetIncomesUri(ProjectIdentification projectId) => Link($"/{projectId.Value}/money/incomes");

    // Редирект находит обсуждение, где лежит операция, и ведёт к ней.
    Uri IUriLocator<FinanceOperationIdentification>.GetUri(FinanceOperationIdentification target)
        => Link($"/{target.ProjectId.Value}/goto/finance-operation/{target.FinanceOperationId}");

    // Отдельной страницы у перевода нет — ведём на сводку по деньгам, где список переводов.
    Uri IUriLocator<MoneyTransferIdentification>.GetUri(MoneyTransferIdentification target)
        => Link($"/{target.ProjectId.Value}/money/moneysummary");

    // Отдельной страницы у метода оплаты больше нет — ведём к панели методов на настройках финансов.
    Uri IUriLocator<PaymentTypeIdentification>.GetUri(PaymentTypeIdentification target)
        => Link($"/{target.ProjectId.Value}/money/setup#{FinancePaymentTypesPanel.AnchorId}");

    // Отдельных страниц у расхода и статьи расходов нет — ведём на расходы проекта.
    Uri IUriLocator<BudgetItemIdentification>.GetUri(BudgetItemIdentification target) => ExpensesUri(target.ProjectId);

    Uri IUriLocator<BudgetCategoryIdentification>.GetUri(BudgetCategoryIdentification target) => ExpensesUri(target.ProjectId);

    private Uri ExpensesUri(ProjectIdentification projectId) => Link($"/{projectId.Value}/money/expenses");

    // PaymentsController живёт на конвенциональном роуте, поэтому проект и заявка — в query.
    Uri IClaimPaymentUriLocator.GetPaymentSuccessUri(ClaimIdentification claimId)
        => Link($"/payments/claimpaymentsuccess?projectId={claimId.ProjectId.Value}&claimId={claimId.ClaimId}");

    Uri IClaimPaymentUriLocator.GetPaymentFailUri(ClaimIdentification claimId)
        => Link($"/payments/claimpaymentfail?projectId={claimId.ProjectId.Value}&claimId={claimId.ClaimId}");

    Uri IClaimPaymentUriLocator.GetUpdatePaymentUri(FinanceOperationIdentification operationId)
        => Link($"/payments/updateclaimpayment?projectId={operationId.ClaimId.ProjectId.Value}&claimId={operationId.ClaimId.ClaimId}&orderId={operationId.FinanceOperationId}");
}
