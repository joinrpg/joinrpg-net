using JoinRpg.DataModel;
using JoinRpg.DataModel.Finances;
using JoinRpg.DomainTypes.Finances;
using JoinRpg.Interfaces;
using JoinRpg.Services.Interfaces;
using JoinRpg.Web.Models.Money;

namespace JoinRpg.Web.Models;

public class MoneyInfoForUserViewModel(IReadOnlyCollection<MoneyTransfer> transfers,
    UserInfoExtended master,
    IUriService urlHelper,
    IReadOnlyCollection<FinanceOperation> operations,
    FinOperationListData operationsData,
    PaymentTypeSummaryViewModel[] payments,
    ICurrentUserAccessor currentUserId,
    ProjectInfo projectInfo,
    UserProfileDetailsBuilder cardBuilder,
    IReadOnlyCollection<BudgetItemInfo> expenses)
{
    public UserProfileDetailsViewModel UserDetails { get; } = cardBuilder.Build(master, projectInfo, currentUserId.UserIdentificationOrDefault, currentUserId.IsAdmin);
    public int ProjectId { get; } = projectInfo.ProjectId;
    public IReadOnlyCollection<MoneyTransferListItemViewModel> Transfers { get; } = transfers
            .OrderBy(f => f.Id)
            .Select(f => new MoneyTransferListItemViewModel(f, currentUserId, projectInfo)).ToArray();

    public FinOperationListViewModel Operations { get; } = new FinOperationListViewModel(projectInfo, urlHelper, operations, operationsData, currentUserId.UserIdentificationOrDefault);

    public MasterBalanceViewModel Balance { get; } = new MasterBalanceViewModel(master, projectInfo, operations, transfers, expenses);

    public IReadOnlyCollection<PaymentTypeSummaryViewModel> PaymentTypeSummary { get; } = payments;
}
