using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DomainTypes.Finances;
using JoinRpg.DomainTypes.ProjectMetadata.Payments;
using JoinRpg.Web.Finances.Expenses;
using JoinRpg.Web.ProjectMasterTools.Finance;

namespace JoinRpg.Web.UriLocators;

public sealed partial class UriLocator :
    IExpensesUriLocator,
    IUriLocator<FinanceOperationIdentification>,
    IUriLocator<MoneyTransferIdentification>,
    IUriLocator<PaymentTypeIdentification>,
    IUriLocator<ExpenseIdentification>,
    IUriLocator<ExpenseCategoryIdentification>
{
    Uri IExpensesUriLocator.GetExpensesUri(ProjectIdentification projectId) => ExpensesUri(projectId);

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
    Uri IUriLocator<ExpenseIdentification>.GetUri(ExpenseIdentification target) => ExpensesUri(target.ProjectId);

    Uri IUriLocator<ExpenseCategoryIdentification>.GetUri(ExpenseCategoryIdentification target) => ExpensesUri(target.ProjectId);

    private Uri ExpensesUri(ProjectIdentification projectId) => Link($"/{projectId.Value}/money/expenses");
}
