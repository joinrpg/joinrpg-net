using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Data.Interfaces;
using JoinRpg.DataModel.Mocks;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Finances;
using JoinRpg.DomainTypes.Interfaces;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Portal.Controllers.WebApi;
using JoinRpg.Services.Export;
using JoinRpg.Services.Interfaces;
using JoinRpg.Web.Finances.BudgetItems;
using JoinRpg.Web.Finances.Incomes;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace JoinRpg.Portal.Test.Controllers;

/// <summary>
/// Ручки доходов (ADR033): читают только доходы, вызывают операции доходов сервиса и не одобряют
/// ничего сами — доход и так создаётся одобренным, а права проверяет сервис.
/// </summary>
public class IncomesControllerTest
{
    private static readonly ProjectIdentification ProjectId = new(1611);

    private static readonly UserIdentification MasterId = new(2);

    [Fact]
    public async Task ListReadsOnlyIncomesAndMapsToDtos()
    {
        var mock = new MockedProject();
        var masterId = new UserIdentification(mock.Master.UserId);
        var repository = new FakeBudgetItemRepository { Items = [Income(masterId, BudgetItemState.Approved)] };
        var controller = CreateController(repository, metadataRepository: new FakeProjectMetadataRepository(mock.ProjectInfo));

        var result = await controller.List(ProjectId);

        repository.RequestedKind.ShouldBe(BudgetItemKind.Income);
        var dto = result.Result.ShouldBeOfType<OkObjectResult>().Value
            .ShouldBeAssignableTo<IReadOnlyList<BudgetItemViewModel>>()!.Single();
        dto.BudgetItemId.ShouldBe(new BudgetItemIdentification(ProjectId, 7));
        dto.CategoryPath.ShouldBe("Спонсоры\\Магазины");
        dto.OccurredAt.ShouldBe(new DateOnly(2026, 3, 1));
        dto.State.ShouldBe(BudgetItemStateView.Approved);
        dto.MasterId.ShouldBe(masterId);
        dto.ActualCost.ShouldBe(10000);
    }

    [Fact]
    public async Task MyReadsIncomesOfCurrentUser()
    {
        var repository = new FakeBudgetItemRepository();
        var controller = CreateController(repository, currentUserId: MasterId);

        _ = await controller.My(ProjectId);

        repository.ByMaster.ShouldBe(MasterId);
        repository.RequestedKind.ShouldBe(BudgetItemKind.Income);
    }

    [Fact]
    public async Task MyWithMasterIdReadsIncomesOfThatMasterNotCurrentUser()
    {
        // Страница Finances/ByMaster/{masterId}: финансист смотрит чужого мастера — нужны доходы мастера страницы.
        var pageMaster = new UserIdentification(77);
        var repository = new FakeBudgetItemRepository();
        var controller = CreateController(repository, currentUserId: MasterId);

        _ = await controller.My(ProjectId, pageMaster);

        repository.ByMaster.ShouldBe(pageMaster);
        repository.RequestedKind.ShouldBe(BudgetItemKind.Income);
    }

    [Fact]
    public async Task SuggestionsAreOfIncomeTree()
    {
        var service = new FakeBudgetItemService();
        var controller = CreateController(new FakeBudgetItemRepository(), service);

        _ = await controller.CategoryPathSuggestions(ProjectId);

        service.SuggestionsKind.ShouldBe(BudgetItemKind.Income);
    }

    [Fact]
    public async Task CreateCallsCreateIncomeWithoutApproval()
    {
        // Даже финансовый администратор: доход создаётся сразу одобренным, отдельного одобрения нет
        var mock = new MockedProject();
        var service = new FakeBudgetItemService();
        var controller = CreateController(
            service: service,
            metadataRepository: new FakeProjectMetadataRepository(mock.ProjectInfo),
            currentUserId: new UserIdentification(mock.Master.UserId));

        var result = await controller.Create(ProjectId, Form());

        result.Result.ShouldBeOfType<OkObjectResult>().Value.ShouldBe(new BudgetItemIdentification(ProjectId, 42));
        var (projectId, request) = service.Created.ShouldNotBeNull();
        projectId.ShouldBe(ProjectId);
        request.ShouldBe(new BudgetItemFields(
            MasterId, "Спонсорский взнос", "Спонсоры\\Магазины", 1, 10000, new DateOnly(2026, 3, 1),
            new MarkdownString("договор"), 1, 9500));
        service.ExpenseOperationCalled.ShouldBeFalse();
    }

    [Fact]
    public async Task EditCallsEditIncome()
    {
        var service = new FakeBudgetItemService();
        var controller = CreateController(service: service);
        var incomeId = new BudgetItemIdentification(ProjectId, 7);

        (await controller.Edit(ProjectId, incomeId, Form())).ShouldBeOfType<BadRequestObjectResult>();
        service.Edited.ShouldBeNull();

        var form = Form();
        form.BudgetItemId = incomeId;
        var result = await controller.Edit(ProjectId, incomeId, form);

        _ = result.ShouldBeOfType<OkResult>();
        var (id, request) = service.Edited.ShouldNotBeNull();
        id.ShouldBe(incomeId);
        request.ShouldBe(new BudgetItemFields(
            MasterId, "Спонсорский взнос", "Спонсоры\\Магазины", 1, 10000, new DateOnly(2026, 3, 1),
            new MarkdownString("договор"), 1, 9500));
        service.ExpenseOperationCalled.ShouldBeFalse();
    }

    [Fact]
    public async Task SetActualMapsWebDtoToIncomeActual()
    {
        var service = new FakeBudgetItemService();
        var controller = CreateController(service: service);
        var incomeId = new BudgetItemIdentification(ProjectId, 7);

        var result = await controller.SetActual(ProjectId, incomeId, new IncomeActualDto(2, 450.50m, new DateOnly(2026, 3, 2)));

        _ = result.ShouldBeOfType<OkResult>();
        service.ActualSet.ShouldBe((incomeId, new BudgetItemActual(2, 450.50m, new DateOnly(2026, 3, 2))));
    }

    [Fact]
    public async Task DeleteCallsDeleteIncome()
    {
        var service = new FakeBudgetItemService();
        var controller = CreateController(service: service);
        var incomeId = new BudgetItemIdentification(ProjectId, 7);

        var result = await controller.Delete(ProjectId, incomeId);

        _ = result.ShouldBeOfType<OkResult>();
        service.Deleted.ShouldBe(incomeId);
    }

    [Fact]
    public async Task ExportReturnsIncomesFile()
    {
        var mock = new MockedProject();
        var masterId = new UserIdentification(mock.Master.UserId);
        var repository = new FakeBudgetItemRepository { Items = [Income(masterId, BudgetItemState.Rejected)] };
        var controller = CreateController(repository, metadataRepository: new FakeProjectMetadataRepository(mock.ProjectInfo));

        var result = await controller.Export(ProjectId, "csv");

        repository.RequestedKind.ShouldBe(BudgetItemKind.Income);
        var file = result.ShouldBeOfType<FileContentResult>();
        file.ContentType.ShouldBe("text/csv");
        file.FileDownloadName.ShouldContain("Доходы");
        var csv = System.Text.Encoding.UTF8.GetString(file.FileContents);
        csv.ShouldContain("Спонсорский взнос");
        csv.ShouldContain("Удалён");
        csv.ShouldContain("Дата получения");
    }

    [Fact]
    public async Task ExportDefaultsToXlsx()
    {
        var controller = CreateController();

        var result = await controller.Export(ProjectId, export: null);

        var file = result.ShouldBeOfType<FileContentResult>();
        file.FileDownloadName.ShouldEndWith(".xlsx");
        file.FileContents.Length.ShouldBeGreaterThan(0);
    }

    private static BudgetItemInfo Income(UserIdentification masterId, BudgetItemState state)
        => new(
            new BudgetItemIdentification(ProjectId, 7),
            Name: "Спонсорский взнос",
            Description: null,
            CategoryPath:
            [
                new BudgetCategoryBriefInfo(new BudgetCategoryIdentification(ProjectId, 1), "Спонсоры"),
                new BudgetCategoryBriefInfo(new BudgetCategoryIdentification(ProjectId, 2), "Магазины"),
            ],
            PlannedQuantity: 1,
            PlannedPrice: 10000,
            ActualQuantity: 1,
            ActualPrice: 10000,
            OccurredAt: new DateOnly(2026, 3, 1),
            State: state,
            MasterId: masterId,
            CreatedById: masterId,
            Kind: BudgetItemKind.Income);

    private static BudgetItemEditViewModel Form()
        => new()
        {
            MasterId = MasterId,
            Name = "Спонсорский взнос",
            CategoryPath = "Спонсоры\\Магазины",
            PlannedQuantity = 1,
            PlannedPrice = 10000,
            ActualQuantity = 1,
            ActualPrice = 9500,
            OccurredAt = new DateOnly(2026, 3, 1),
            Description = "договор",
        };

    private static readonly IExportDataService ExportDataService =
        new ServiceCollection().AddJoinExportService().BuildServiceProvider().GetRequiredService<IExportDataService>();

    private static IncomesController CreateController(
        FakeBudgetItemRepository? repository = null,
        FakeBudgetItemService? service = null,
        FakeProjectMetadataRepository? metadataRepository = null,
        UserIdentification? currentUserId = null)
        => new(
            repository ?? new FakeBudgetItemRepository(),
            service ?? new FakeBudgetItemService(),
            new FakeCurrentUserAccessor(currentUserId ?? MasterId),
            metadataRepository ?? new FakeProjectMetadataRepository(new MockedProject().ProjectInfo),
            ExportDataService,
            new StubUriService());

    private sealed class FakeBudgetItemRepository : IBudgetItemRepository
    {
        public IReadOnlyCollection<BudgetItemInfo> Items { get; init; } = [];

        public UserIdentification? ByMaster { get; private set; }

        /// <summary>Вид, запрошенный последним чтением, — контроллер доходов обязан просить только доходы.</summary>
        public BudgetItemKind? RequestedKind { get; private set; }

        public Task<IReadOnlyCollection<BudgetItemInfo>> GetBudgetItems(ProjectIdentification projectId, BudgetItemKind kind)
        {
            RequestedKind = kind;
            return Task.FromResult(Items);
        }

        public Task<IReadOnlyCollection<BudgetItemInfo>> GetBudgetItemsByMaster(ProjectIdentification projectId, UserIdentification masterId, BudgetItemKind kind)
        {
            ByMaster = masterId;
            RequestedKind = kind;
            return Task.FromResult(Items);
        }

        public Task<IReadOnlyCollection<BudgetCategoryInfo>> GetCategories(ProjectIdentification projectId, BudgetItemKind kind)
        {
            RequestedKind = kind;
            return Task.FromResult<IReadOnlyCollection<BudgetCategoryInfo>>([]);
        }

        public Task<bool> HasActualExpensesInPeriod(ProjectIdentification projectId, DateTime fromUtc, DateTime toUtc)
            => throw new NotSupportedException();
    }

    private sealed class FakeBudgetItemService : IBudgetItemService
    {
        public (ProjectIdentification ProjectId, BudgetItemFields Fields)? Created { get; private set; }

        public (BudgetItemIdentification Id, BudgetItemFields Fields)? Edited { get; private set; }

        public (BudgetItemIdentification Id, BudgetItemActual Actual)? ActualSet { get; private set; }

        public BudgetItemIdentification? Deleted { get; private set; }

        public BudgetItemKind? SuggestionsKind { get; private set; }

        /// <summary>Контроллер доходов вызвал операцию расхода (в т. ч. одобрение) — ошибка.</summary>
        public bool ExpenseOperationCalled { get; private set; }

        public Task<BudgetItemIdentification> CreateIncome(ProjectIdentification projectId, BudgetItemFields fields)
        {
            Created = (projectId, fields);
            return Task.FromResult(new BudgetItemIdentification(projectId, 42));
        }

        public Task EditIncome(BudgetItemIdentification incomeId, BudgetItemFields fields)
        {
            Edited = (incomeId, fields);
            return Task.CompletedTask;
        }

        public Task SetIncomeActual(BudgetItemIdentification incomeId, BudgetItemActual actual)
        {
            ActualSet = (incomeId, actual);
            return Task.CompletedTask;
        }

        public Task DeleteIncome(BudgetItemIdentification incomeId)
        {
            Deleted = incomeId;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyCollection<string>> LoadCategoryPathSuggestions(ProjectIdentification projectId, BudgetItemKind kind)
        {
            SuggestionsKind = kind;
            return Task.FromResult<IReadOnlyCollection<string>>([]);
        }

        public Task<BudgetItemIdentification> CreateExpense(ProjectIdentification projectId, BudgetItemFields fields)
            => ExpenseOperation<BudgetItemIdentification>();

        public Task<bool> EditExpense(BudgetItemIdentification expenseId, BudgetItemFields fields) => ExpenseOperation<bool>();

        public Task SetExpenseActual(BudgetItemIdentification expenseId, BudgetItemActual actual) => ExpenseOperation<bool>();

        public Task ApproveExpense(BudgetItemIdentification expenseId, MarkdownString? comment) => ExpenseOperation<bool>();

        public Task RejectExpense(BudgetItemIdentification expenseId, MarkdownString? comment) => ExpenseOperation<bool>();

        private Task<T> ExpenseOperation<T>()
        {
            ExpenseOperationCalled = true;
            return Task.FromResult(default(T)!);
        }
    }

    private sealed class FakeProjectMetadataRepository(ProjectInfo projectInfo) : IProjectMetadataRepository
    {
        public Task<ProjectInfo> GetProjectMetadata(ProjectIdentification projectId, bool ignoreCache = false)
            => Task.FromResult(projectInfo);

        public Task<ProjectDetails> GetProjectDetails(ProjectInfo projectInfo) => throw new NotSupportedException();

        public void PrimeCache(ProjectInfo projectInfo)
        {
        }
    }

    private sealed class StubUriService : IUriService
    {
        public string Get(ILinkable link) => GetUri(link).ToString();

        public Uri GetUri(ILinkable link) => new("https://joinrpg.ru/");
    }
}
