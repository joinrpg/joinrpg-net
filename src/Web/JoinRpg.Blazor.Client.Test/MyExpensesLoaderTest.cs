using Bunit;
using JoinRpg.Blazor.Client.ApiClients;
using JoinRpg.Blazor.Client.Expenses;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.WebComponents;
using JoinRpg.DomainTypes.Finances;
using JoinRpg.Web.Finances.BudgetItems;
using JoinRpg.Web.Finances.Expenses;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Xunit;

namespace JoinRpg.Blazor.Client.Test;

public class MyExpensesLoaderTest : BunitContext
{
    private static readonly ProjectIdentification ProjectId = new(1);

    // Мастер страницы «Мои деньги» — не обязательно тот, кто её смотрит.
    private static readonly UserIdentification PageMasterId = new(42);

    private readonly FakeExpensesClient client = new(Expenses);

    public MyExpensesLoaderTest()
    {
        Services.AddSingleton<IExpensesClient>(client);
        Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void TotalsExcludeRejectedAndApprovedCountsPlannedCost()
    {
        var cut = Render<MyExpensesLoader>(p => p.Add(x => x.ProjectId, ProjectId).Add(x => x.MasterId, PageMasterId));

        // 2×1500 + 10×100 = 4000; Rejected (5×1000) не учитывается ни в одной сумме.
        cut.Markup.ShouldContain("Запланировано:");
        cut.Markup.ShouldContain("Одобрено:");
        cut.FindAll("b").Select(e => e.TextContent.Trim()).ToArray().ShouldBe(["4000 ₽", "3000 ₽"]);
    }

    [Fact]
    public void MasterColumnHidden()
    {
        var cut = Render<MyExpensesLoader>(p => p.Add(x => x.ProjectId, ProjectId).Add(x => x.MasterId, PageMasterId));

        cut.FindAll("th").ShouldNotContain(header => header.TextContent.Trim() == "Мастер");
        cut.Markup.ShouldNotContain("Иван Мастеров");
        cut.Markup.ShouldContain("Аренда зала");
    }

    [Fact]
    public void LoadsExpensesOfPageMasterNotViewer()
    {
        _ = Render<MyExpensesLoader>(p => p.Add(x => x.ProjectId, ProjectId).Add(x => x.MasterId, PageMasterId));

        client.RequestedMasterId.ShouldBe(PageMasterId);
    }

    [Fact]
    public void LoadRefusalShowsReasonInsteadOfLoading()
    {
        client.LoadFailure = new ServerProblemException("Недостаточно прав для этого действия");

        var cut = Render<MyExpensesLoader>(p => p.Add(x => x.ProjectId, ProjectId).Add(x => x.MasterId, PageMasterId));

        cut.Find("[role=alert]").TextContent.ShouldContain("Не удалось загрузить: Недостаточно прав для этого действия");
        cut.FindAll("table").ShouldBeEmpty();
    }

    private static readonly BudgetItemViewModel[] Expenses =
    [
        new(
            new BudgetItemIdentification(ProjectId, 1),
            "Аренда зала",
            "Аренда базы\\Жилые корпуса",
            PlannedQuantity: 2,
            PlannedPrice: 1500,
            ActualQuantity: null,
            ActualPrice: null,
            OccurredAt: null,
            State: BudgetItemStateView.Approved,
            MasterName: "Иван Мастеров",
            CreatedByName: "Иван Мастеров"),
        new(
            new BudgetItemIdentification(ProjectId, 2),
            "Канцелярия",
            "Оргвзнос\\Расходники",
            PlannedQuantity: 10,
            PlannedPrice: 100,
            ActualQuantity: null,
            ActualPrice: null,
            OccurredAt: null,
            State: BudgetItemStateView.Proposed,
            MasterName: "Иван Мастеров",
            CreatedByName: "Иван Мастеров"),
        new(
            new BudgetItemIdentification(ProjectId, 3),
            "Лишний реквизит",
            "Реквизит",
            PlannedQuantity: 5,
            PlannedPrice: 1000,
            ActualQuantity: null,
            ActualPrice: null,
            OccurredAt: null,
            State: BudgetItemStateView.Rejected,
            MasterName: "Иван Мастеров",
            CreatedByName: "Иван Мастеров"),
    ];

    private sealed class FakeExpensesClient(BudgetItemViewModel[] myExpenses) : IExpensesClient
    {
        /// <summary>Мастер, чьи расходы запросил остров; null — «текущего пользователя».</summary>
        public UserIdentification? RequestedMasterId { get; private set; }

        /// <summary>Исключение, которое бросит <c>GetMyExpenses</c>; null — загрузка успешна.</summary>
        public Exception? LoadFailure { get; set; }

        public Task<IReadOnlyList<BudgetItemViewModel>> GetMyExpenses(ProjectIdentification projectId, UserIdentification? masterId = null)
        {
            RequestedMasterId = masterId;
            return LoadFailure is { } failure
                ? Task.FromException<IReadOnlyList<BudgetItemViewModel>>(failure)
                : Task.FromResult<IReadOnlyList<BudgetItemViewModel>>(myExpenses);
        }

        public Task<IReadOnlyList<BudgetItemViewModel>> GetExpenses(ProjectIdentification projectId)
            => throw new NotSupportedException();

        public Task<IReadOnlyCollection<BudgetCategoryInfo>> GetCategories(ProjectIdentification projectId)
            => throw new NotSupportedException();

        public Task<IReadOnlyCollection<string>> GetCategoryPathSuggestions(ProjectIdentification projectId)
            => throw new NotSupportedException();

        public Task<BudgetItemIdentification> CreateExpense(ProjectIdentification projectId, BudgetItemEditViewModel model)
            => throw new NotSupportedException();

        public Task EditExpense(BudgetItemIdentification expenseId, BudgetItemEditViewModel model)
            => throw new NotSupportedException();

        public Task SetExpenseActual(BudgetItemIdentification expenseId, ExpenseActualDto model)
            => throw new NotSupportedException();

        public Task ApproveExpense(BudgetItemIdentification expenseId, string? comment)
            => throw new NotSupportedException();

        public Task RejectExpense(BudgetItemIdentification expenseId, string? comment)
            => throw new NotSupportedException();
    }
}
