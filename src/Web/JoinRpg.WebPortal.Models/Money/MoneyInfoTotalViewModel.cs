using JoinRpg.DataModel;
using JoinRpg.DataModel.Finances;
using JoinRpg.DomainTypes.Finances;
using JoinRpg.Interfaces;

namespace JoinRpg.Web.Models;

public class MoneyInfoTotalViewModel(ProjectInfo project,
    IReadOnlyCollection<MoneyTransfer> transfers,
    IReadOnlyCollection<FinanceOperation> operations,
    IReadOnlyCollection<BudgetItemInfo> expenses,
    IReadOnlyCollection<BudgetItemInfo> incomes,
    PaymentTypeSummaryViewModel[] payments,
    ICurrentUserAccessor currentUserId,
    IReadOnlyCollection<UserInfo> masters)
{
    public int ProjectId { get; } = project.ProjectId;

    public IReadOnlyCollection<MasterBalanceViewModel> Balance { get; } = MasterBalanceBuilder.ToMasterBalanceViewModels(masters, operations, transfers, expenses, incomes, project);

    public BudgetSummaryViewModel? ExpenseSummary { get; } = expenses.Count > 0 ? BudgetSummaryBuilder.Build(BudgetItemKind.Expense, expenses) : null;

    public BudgetSummaryViewModel? IncomeSummary { get; } = incomes.Count > 0 ? BudgetSummaryBuilder.Build(BudgetItemKind.Income, incomes) : null;

    public IReadOnlyCollection<PaymentTypeSummaryViewModel> PaymentTypeSummary { get; } = payments;

    public IReadOnlyCollection<MoneyTransferListItemViewModel> Transfers { get; set; } = transfers.Select(transfer =>
            new MoneyTransferListItemViewModel(transfer, currentUserId, project)).ToArray();
}
