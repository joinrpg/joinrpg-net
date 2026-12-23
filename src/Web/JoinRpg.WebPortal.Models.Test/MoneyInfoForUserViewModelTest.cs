using JoinRpg.Common.PrimitiveTypes.Users;
using JoinRpg.Data.Interfaces;
using JoinRpg.DataModel.Mocks;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Finances;
using JoinRpg.DomainTypes.Interfaces;
using JoinRpg.DomainTypes.Users;
using JoinRpg.Interfaces;
using JoinRpg.Services.Interfaces;
using JoinRpg.Web.Models.Money;
using JoinRpg.Web.UserProfile;

namespace JoinRpg.WebPortal.Models.Test;

/// <summary>
/// Страница «деньги мастера» (ByMaster) должна учитывать расходы мастера в блоке «Итого»:
/// иначе колонки «Расходы»/«Запланировано» всегда нули, а «Денег на руках» завышено.
/// </summary>
public class MoneyInfoForUserViewModelTest
{
    private readonly MockedProject mock = new();

    private static readonly ProjectIdentification ProjectId = new(1);

    private static BudgetItemInfo Expense(
        int masterUserId,
        BudgetItemState state,
        int plannedQuantity,
        int plannedPrice,
        int? actualQuantity = null,
        int? actualPrice = null)
        => new(
            new BudgetItemIdentification(ProjectId, masterUserId),
            $"Расход {masterUserId}",
            Description: null,
            [],
            plannedQuantity,
            plannedPrice,
            actualQuantity,
            actualPrice,
            OccurredAt: null,
            state,
            MasterId: new UserIdentification(masterUserId),
            CreatedById: new UserIdentification(masterUserId),
            BudgetItemKind.Expense);

    private MoneyInfoForUserViewModel BuildViewModel(params BudgetItemInfo[] expenses)
        => BuildViewModel(new FakeCurrentUserAccessor(), expenses, incomes: []);

    private MoneyInfoForUserViewModel BuildViewModel(BudgetItemInfo[] expenses, BudgetItemInfo[] incomes)
        => BuildViewModel(new FakeCurrentUserAccessor(), expenses, incomes);

    private MoneyInfoForUserViewModel BuildViewModel(ICurrentUserAccessor currentUser, params BudgetItemInfo[] expenses)
        => BuildViewModel(currentUser, expenses, incomes: []);

    private MoneyInfoForUserViewModel BuildViewModel(ICurrentUserAccessor currentUser, BudgetItemInfo[] expenses, BudgetItemInfo[] incomes)
        => new(
            transfers: [],
            mock.MasterInfo,
            urlHelper: new FakeUriService(),
            operations: [],
            operationsData: new FinOperationListData(new Dictionary<ClaimIdentification, ClaimWithPlayer>(), new Dictionary<UserIdentification, UserInfoHeader>()),
            payments: [],
            currentUserId: currentUser,
            projectInfo: mock.ProjectInfo,
            cardBuilder: new UserProfileDetailsBuilder(new FakeAvatarUriResolver()),
            expenses,
            incomes);

    [Fact]
    public void Balance_CountsMasterIncomes()
    {
        var income = Expense(mock.Master.UserId, BudgetItemState.Approved, 1, 1000, 1, 700) with { Kind = BudgetItemKind.Income };
        var expense = Expense(mock.Master.UserId, BudgetItemState.Approved, 2, 100, 2, 90);

        var viewModel = BuildViewModel([expense], [income]);

        viewModel.Balance.IncomesBalance.ShouldBe(700);
        viewModel.Balance.Total.ShouldBe(700 - 180);
    }

    [Fact]
    public void Balance_CountsMasterExpenses()
    {
        var viewModel = BuildViewModel(Expense(mock.Master.UserId, BudgetItemState.Approved, 2, 100, 2, 90));

        viewModel.Balance.ExpensesBalance.ShouldBe(-180);
        viewModel.Balance.Total.ShouldBe(-180);
    }

    [Fact]
    public void Balance_IgnoresOtherMastersExpenses()
    {
        var other = mock.CreateMaster();

        var viewModel = BuildViewModel(Expense(other.UserId, BudgetItemState.Approved, 1, 100, 1, 100));

        viewModel.Balance.ExpensesBalance.ShouldBe(0);
        viewModel.Balance.Total.ShouldBe(0);
        viewModel.Balance.AnythingEverHappens().ShouldBeFalse();
    }

    [Fact]
    public void MasterId_IsPageMasterNotViewer()
    {
        var viewer = mock.CreateMaster();

        var viewModel = BuildViewModel(new JoinRpg.DataModel.Mocks.Fakes.FakeCurrentUserAccessor(viewer.UserId));

        viewModel.MasterId.ShouldBe(new UserIdentification(mock.Master.UserId));
        viewModel.IsOwnPage.ShouldBeFalse();
    }

    [Fact]
    public void IsOwnPage_WhenMasterViewsOwnPage()
    {
        var viewModel = BuildViewModel(new JoinRpg.DataModel.Mocks.Fakes.FakeCurrentUserAccessor(mock.Master.UserId));

        viewModel.IsOwnPage.ShouldBeTrue();
    }

    private class FakeUriService : IUriService
    {
        public string Get(ILinkable link) => "";

        public Uri GetUri(ILinkable link) => new("https://example.com/");
    }

    private class FakeCurrentUserAccessor : ICurrentUserAccessor
    {
        public int? UserIdOrDefault => null;

        public UserDisplayName DisplayName => new("Мастер", null);

        public bool IsAdmin => false;

        public AvatarIdentification? Avatar => null;
    }

    private class FakeAvatarUriResolver : IAvatarUriResolver
    {
        public Uri GetAvatarUri(string? cachedUri, string originalUri) => new(originalUri);
    }
}
