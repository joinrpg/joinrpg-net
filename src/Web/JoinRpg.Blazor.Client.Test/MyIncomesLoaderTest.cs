using Bunit;
using JoinRpg.Blazor.Client.ApiClients;
using JoinRpg.Blazor.Client.Incomes;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.WebComponents;
using JoinRpg.DomainTypes.Finances;
using JoinRpg.Web.Finances.BudgetItems;
using JoinRpg.Web.Finances.Incomes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Xunit;

namespace JoinRpg.Blazor.Client.Test;

/// <summary>«Мои доходы» на странице «Мои деньги» (ADR033 §5): итог полученного и грид без мастера, только просмотр.</summary>
public class MyIncomesLoaderTest : BunitContext
{
    private static readonly ProjectIdentification ProjectId = new(1);

    private static readonly BudgetItemViewModel Received = new(
        new BudgetItemIdentification(ProjectId, 1),
        "Спонсор",
        "Спонсоры",
        PlannedQuantity: 1,
        PlannedPrice: 10000,
        ActualQuantity: 1,
        ActualPrice: 7000,
        OccurredAt: null,
        State: BudgetItemStateView.Approved,
        MasterName: "Иван Мастеров",
        CreatedByName: "Иван Мастеров");

    private static readonly BudgetItemViewModel[] Incomes =
    [
        Received,
        // Запланированный: факта нет — в «Получено» не входит
        Received with { BudgetItemId = new BudgetItemIdentification(ProjectId, 2), Name = "Грант", ActualQuantity = null, ActualPrice = null },
        // Удалённый — не входит ни в какие суммы
        Received with { BudgetItemId = new BudgetItemIdentification(ProjectId, 3), Name = "Ошибочный", ActualPrice = 5000, State = BudgetItemStateView.Rejected },
    ];

    // Мастер страницы «Мои деньги» — не обязательно тот, кто её смотрит.
    private static readonly UserIdentification PageMasterId = new(42);

    private readonly FakeIncomesClient client = new(Incomes);

    public MyIncomesLoaderTest()
    {
        Services.AddSingleton<IIncomesClient>(client);
        Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void ReceivedTotalCountsOnlyFactOfNotDeleted()
    {
        var cut = Render<MyIncomesLoader>(p => p.Add(x => x.ProjectId, ProjectId).Add(x => x.MasterId, PageMasterId));

        cut.Markup.ShouldContain("Получено:");
        cut.FindAll("b").Select(e => e.TextContent.Trim()).ToArray().ShouldBe(["7000 ₽"]);
    }

    [Fact]
    public void MasterColumnHiddenAndNoActions()
    {
        var cut = Render<MyIncomesLoader>(p => p.Add(x => x.ProjectId, ProjectId).Add(x => x.MasterId, PageMasterId));

        cut.FindAll("th").ShouldNotContain(header => header.TextContent.Trim() == "Мастер");
        cut.Markup.ShouldNotContain("Иван Мастеров");
        cut.Markup.ShouldContain("Грант");
        cut.FindAll("button").ShouldBeEmpty();
    }

    [Fact]
    public void LoadsIncomesOfPageMasterNotViewer()
    {
        _ = Render<MyIncomesLoader>(p => p.Add(x => x.ProjectId, ProjectId).Add(x => x.MasterId, PageMasterId));

        client.RequestedMasterId.ShouldBe(PageMasterId);
    }

    [Fact]
    public void LoadRefusalShowsReasonInsteadOfLoading()
    {
        client.LoadFailure = new ServerProblemException("Недостаточно прав для этого действия");

        var cut = Render<MyIncomesLoader>(p => p.Add(x => x.ProjectId, ProjectId).Add(x => x.MasterId, PageMasterId));

        cut.Find("[role=alert]").TextContent.ShouldContain("Не удалось загрузить: Недостаточно прав для этого действия");
        cut.FindAll("table").ShouldBeEmpty();
    }

    private sealed class FakeIncomesClient(BudgetItemViewModel[] myIncomes) : IIncomesClient
    {
        /// <summary>Мастер, чьи доходы запросил остров; null — «текущего пользователя».</summary>
        public UserIdentification? RequestedMasterId { get; private set; }

        /// <summary>Исключение, которое бросит <c>GetMyIncomes</c>; null — загрузка успешна.</summary>
        public Exception? LoadFailure { get; set; }

        public Task<IReadOnlyList<BudgetItemViewModel>> GetMyIncomes(ProjectIdentification projectId, UserIdentification? masterId = null)
        {
            RequestedMasterId = masterId;
            return LoadFailure is { } failure
                ? Task.FromException<IReadOnlyList<BudgetItemViewModel>>(failure)
                : Task.FromResult<IReadOnlyList<BudgetItemViewModel>>(myIncomes);
        }

        public Task<IReadOnlyList<BudgetItemViewModel>> GetIncomes(ProjectIdentification projectId)
            => throw new NotSupportedException();

        public Task<IReadOnlyCollection<string>> GetCategoryPathSuggestions(ProjectIdentification projectId)
            => throw new NotSupportedException();

        public Task<BudgetItemIdentification> CreateIncome(ProjectIdentification projectId, BudgetItemEditViewModel model)
            => throw new NotSupportedException();

        public Task EditIncome(BudgetItemIdentification incomeId, BudgetItemEditViewModel model)
            => throw new NotSupportedException();

        public Task SetIncomeActual(BudgetItemIdentification incomeId, IncomeActualDto model)
            => throw new NotSupportedException();

        public Task DeleteIncome(BudgetItemIdentification incomeId)
            => throw new NotSupportedException();
    }
}
