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
    IReadOnlyCollection<BudgetItemInfo> expenses,
    IReadOnlyCollection<BudgetItemInfo> incomes)
{
    public UserProfileDetailsViewModel UserDetails { get; } = cardBuilder.Build(master, projectInfo, currentUserId.UserIdentificationOrDefault, currentUserId.IsAdmin);
    public int ProjectId { get; } = projectInfo.ProjectId;

    /// <summary>Мастер страницы — его статьи показывают острова раздела, а не статьи смотрящего.</summary>
    public UserIdentification MasterId { get; } = master.UserId;

    /// <summary>Мастер смотрит свою страницу («Мои расходы»), а не чужую («Расходы мастера»).</summary>
    public bool IsOwnPage { get; } = master.UserId == currentUserId.UserIdentificationOrDefault;
    public IReadOnlyCollection<MoneyTransferListItemViewModel> Transfers { get; } = transfers
            .OrderBy(f => f.Id)
            .Select(f => new MoneyTransferListItemViewModel(f, currentUserId, projectInfo)).ToArray();

    public FinOperationListViewModel Operations { get; } = new FinOperationListViewModel(projectInfo, urlHelper, operations, operationsData, currentUserId.UserIdentificationOrDefault);

    public MasterBalanceViewModel Balance { get; } = new MasterBalanceViewModel(master, projectInfo, operations, transfers, expenses, incomes);

    public IReadOnlyCollection<PaymentTypeSummaryViewModel> PaymentTypeSummary { get; } = payments;
}
