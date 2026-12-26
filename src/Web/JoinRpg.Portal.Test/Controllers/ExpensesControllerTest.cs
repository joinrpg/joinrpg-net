using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Data.Interfaces;
using JoinRpg.DataModel.Mocks;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Finances;
using JoinRpg.DomainTypes.Interfaces;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Portal.Controllers.WebApi;
using JoinRpg.Portal.Infrastructure.Authorization;
using JoinRpg.Services.Export;
using JoinRpg.Services.Interfaces;
using JoinRpg.Web.Finances.BudgetItems;
using JoinRpg.Web.Finances.Expenses;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace JoinRpg.Portal.Test.Controllers;

/// <summary>
/// Ручки расходов: доменные <see cref="BudgetItemInfo"/> превращаются в <see cref="BudgetItemViewModel"/>
/// с путём категории и именами мастеров из метаданных проекта, «мои расходы» — по текущему пользователю,
/// создание склеивает форму с проектом; согласование требует <see cref="Permission.CanManageMoney"/>.
/// </summary>
public class ExpensesControllerTest
{
    private static readonly ProjectIdentification ProjectId = new(1611);

    // Совпадает с UserId мастера по умолчанию в MockedProject; важно только для currentUserId.
    private static readonly UserIdentification MasterId = new(2);

    [Fact]
    public async Task ListMapsDomainToDtos()
    {
        // Имена берутся из ProjectInfo — заводим обоих мастеров в моке проекта.
        var mock = new MockedProject();
        var otherMaster = mock.CreateMaster("Мастера Маша");
        mock.ReInitProjectInfo();
        var masterId = new UserIdentification(mock.Master.UserId);
        var expense = new BudgetItemInfo(
            new BudgetItemIdentification(ProjectId, 7),
            Name: "Аренда столов",
            Description: new MarkdownString("**Договор** с базой"),
            CategoryPath:
            [
                new BudgetCategoryBriefInfo(new BudgetCategoryIdentification(ProjectId, 1), "Аренда базы"),
                new BudgetCategoryBriefInfo(new BudgetCategoryIdentification(ProjectId, 2), "Инвентарь"),
            ],
            PlannedQuantity: 10,
            PlannedPrice: 300,
            ActualQuantity: null,
            ActualPrice: null,
            OccurredAt: null,
            State: BudgetItemState.Proposed,
            MasterId: masterId,
            CreatedById: new(otherMaster.UserId),
            Kind: BudgetItemKind.Expense);
        var repository = new FakeBudgetItemRepository { Expenses = [expense] };
        var controller = CreateController(
            repository,
            metadataRepository: new FakeProjectMetadataRepository(mock.ProjectInfo));

        var result = await controller.List(ProjectId);

        // Контроллер расходов читает только расходы (ADR033 §2)
        repository.RequestedKind.ShouldBe(BudgetItemKind.Expense);

        var dto = result.Result.ShouldBeOfType<OkObjectResult>().Value
            .ShouldBeAssignableTo<IReadOnlyList<BudgetItemViewModel>>()!.Single();
        dto.BudgetItemId.ShouldBe(expense.BudgetItemId);
        dto.Name.ShouldBe("Аренда столов");
        dto.CategoryPath.ShouldBe("Аренда базы\\Инвентарь");
        dto.Description.ShouldBe("**Договор** с базой");
        dto.State.ShouldBe(BudgetItemStateView.Proposed);
        dto.MasterName.ShouldBe("Master");
        dto.CreatedByName.ShouldBe("Мастера Маша");
        dto.PlannedCost.ShouldBe(3000);
    }

    [Fact]
    public async Task MyLoadsExpensesOfCurrentUser()
    {
        var repository = new FakeBudgetItemRepository();
        var controller = CreateController(repository, currentUserId: MasterId);

        _ = await controller.My(ProjectId);

        repository.ByMaster.ShouldBe(MasterId);
        repository.RequestedKind.ShouldBe(BudgetItemKind.Expense);
    }

    [Fact]
    public async Task MyWithMasterIdLoadsExpensesOfThatMasterNotCurrentUser()
    {
        // Страница Finances/ByMaster/{masterId}: финансист смотрит чужого мастера — нужны расходы мастера страницы.
        var pageMaster = new UserIdentification(77);
        var repository = new FakeBudgetItemRepository();
        var controller = CreateController(repository, currentUserId: MasterId);

        _ = await controller.My(ProjectId, pageMaster);

        repository.ByMaster.ShouldBe(pageMaster);
    }

    [Fact]
    public async Task CreatePassesFormToService()
    {
        var service = new FakeExpenseService();
        var controller = CreateController(service: service);
        var spentAt = new DateOnly(2026, 2, 15);
        var form = new BudgetItemEditViewModel
        {
            MasterId = MasterId,
            Name = "Аренда столов",
            CategoryPath = "Аренда базы\\Инвентарь",
            PlannedQuantity = 10,
            PlannedPrice = 300,
            OccurredAt = spentAt,
            ActualQuantity = 2,
            ActualPrice = 280,
            Description = "описание",
        };

        var result = await controller.Create(ProjectId, form);

        result.Result.ShouldBeOfType<OkObjectResult>().Value
            .ShouldBe(new BudgetItemIdentification(ProjectId, 42));
        var request = service.Created.ShouldBeOfType<(ProjectIdentification, BudgetItemFields)>();
        request.Item1.ShouldBe(ProjectId);
        request.Item2.MasterId.ShouldBe(MasterId);
        request.Item2.Name.ShouldBe("Аренда столов");
        request.Item2.CategoryPath.ShouldBe("Аренда базы\\Инвентарь");
        request.Item2.PlannedQuantity.ShouldBe(10);
        request.Item2.PlannedPrice.ShouldBe(300);
        request.Item2.OccurredAt.ShouldBe(spentAt);
        request.Item2.ActualQuantity.ShouldBe(2);
        request.Item2.ActualPrice.ShouldBe(280);
        request.Item2.Description.ShouldBe(new MarkdownString("описание"));
    }

    [Fact]
    public async Task CreateWithoutQuantityTakesOne()
    {
        var service = new FakeExpenseService();
        var form = CreateForm();
        form.PlannedQuantity = null;

        _ = await CreateController(service: service).Create(ProjectId, form);

        var request = service.Created.ShouldBeOfType<(ProjectIdentification, BudgetItemFields)>();
        request.Item2.PlannedQuantity.ShouldBe(1);
    }

    [Fact]
    public async Task CreateWithMoneyRightsApprovesExpenseAfterCreation()
    {
        // Финансовый администратор: отдельный вызов ApproveExpense сразу после создания
        var mock = new MockedProject();
        var service = new FakeExpenseService();
        var controller = CreateController(
            service: service,
            metadataRepository: new FakeProjectMetadataRepository(mock.ProjectInfo),
            currentUserId: new UserIdentification(mock.Master.UserId));

        var result = await controller.Create(ProjectId, CreateForm());

        result.Result.ShouldBeOfType<OkObjectResult>().Value
            .ShouldBe(new BudgetItemIdentification(ProjectId, 42));
        _ = service.Created.ShouldBeOfType<(ProjectIdentification, BudgetItemFields)>();
        var approved = service.Approved.ShouldBeOfType<(BudgetItemIdentification, MarkdownString?)>();
        approved.Item1.ShouldBe(new BudgetItemIdentification(ProjectId, 42));
        approved.Item2.ShouldBeNull();
    }

    [Fact]
    public async Task CreateWithoutMoneyRightsLeavesExpenseProposed()
    {
        var mock = new MockedProject();
        var masterWithoutMoney = mock.CreateMaster("Безденежный");
        mock.Project.ProjectAcls.Single(acl => acl.UserId == masterWithoutMoney.UserId).CanManageMoney = false;
        mock.ReInitProjectInfo();
        var service = new FakeExpenseService();
        var controller = CreateController(
            service: service,
            metadataRepository: new FakeProjectMetadataRepository(mock.ProjectInfo),
            currentUserId: new UserIdentification(masterWithoutMoney.UserId));

        _ = await controller.Create(ProjectId, CreateForm());

        _ = service.Created.ShouldBeOfType<(ProjectIdentification, BudgetItemFields)>();
        service.Approved.ShouldBeNull();
    }

    private static BudgetItemEditViewModel CreateForm(int? expenseId = null)
        => new()
        {
            BudgetItemId = expenseId is { } id ? new BudgetItemIdentification(ProjectId, id) : null,
            MasterId = MasterId,
            Name = "Аренда столов",
            CategoryPath = "Аренда базы\\Инвентарь",
            PlannedQuantity = 10,
            PlannedPrice = 300,
        };

    /// <summary>Без id в форме пустое количество прошло бы проверку как у новой статьи и стало бы единицей.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData(8)]
    public async Task EditRejectsFormOfOtherItem(int? formExpenseId)
    {
        var service = new FakeExpenseService();

        var result = await CreateController(service: service)
            .Edit(ProjectId, new BudgetItemIdentification(ProjectId, 7), CreateForm(formExpenseId));

        _ = result.ShouldBeOfType<BadRequestObjectResult>();
        service.Edited.ShouldBeNull();
    }

    [Fact]
    public async Task EditPassesTypedIdAndMapsForm()
    {
        var service = new FakeExpenseService();
        var controller = CreateController(service: service);
        var spentAt = new DateOnly(2026, 3, 1);
        var form = new BudgetItemEditViewModel
        {
            BudgetItemId = new BudgetItemIdentification(ProjectId, 7),
            MasterId = MasterId,
            Name = "Аренда столов",
            CategoryPath = "Аренда базы\\Инвентарь",
            PlannedQuantity = 12,
            PlannedPrice = 350,
            OccurredAt = spentAt,
            ActualQuantity = 3,
            ActualPrice = 340,
            Description = "новое описание",
        };

        var result = await controller.Edit(ProjectId, new BudgetItemIdentification(ProjectId, 7), form);

        _ = result.ShouldBeOfType<OkResult>();
        var edited = service.Edited.ShouldBeOfType<(BudgetItemIdentification Id, BudgetItemFields Request)>();
        edited.Id.ShouldBe(new BudgetItemIdentification(ProjectId, 7));
        edited.Request.MasterId.ShouldBe(MasterId);
        edited.Request.Name.ShouldBe("Аренда столов");
        edited.Request.CategoryPath.ShouldBe("Аренда базы\\Инвентарь");
        edited.Request.PlannedQuantity.ShouldBe(12);
        edited.Request.PlannedPrice.ShouldBe(350);
        edited.Request.OccurredAt.ShouldBe(spentAt);
        edited.Request.ActualQuantity.ShouldBe(3);
        edited.Request.ActualPrice.ShouldBe(340);
        edited.Request.Description.ShouldBe(new MarkdownString("новое описание"));
    }

    [Fact]
    public async Task EditWithApprovalResetAndMoneyRightsReapprovesExpense()
    {
        // Правка сбросила одобрение, редактирующий — финансовый администратор: одобрение восстановлено
        var mock = new MockedProject();
        var service = new FakeExpenseService() { EditApprovalReset = true };
        var controller = CreateController(
            service: service,
            metadataRepository: new FakeProjectMetadataRepository(mock.ProjectInfo),
            currentUserId: new UserIdentification(mock.Master.UserId));

        var result = await controller.Edit(ProjectId, new BudgetItemIdentification(ProjectId, 7), CreateForm(expenseId: 7));

        _ = result.ShouldBeOfType<OkResult>();
        var approved = service.Approved.ShouldBeOfType<(BudgetItemIdentification, MarkdownString?)>();
        approved.Item1.ShouldBe(new BudgetItemIdentification(ProjectId, 7));
        approved.Item2.ShouldBeNull();
    }

    [Fact]
    public async Task EditWithApprovalResetWithoutMoneyRightsLeavesExpenseProposed()
    {
        var mock = new MockedProject();
        var masterWithoutMoney = mock.CreateMaster("Безденежный");
        mock.Project.ProjectAcls.Single(acl => acl.UserId == masterWithoutMoney.UserId).CanManageMoney = false;
        mock.ReInitProjectInfo();
        var service = new FakeExpenseService() { EditApprovalReset = true };
        var controller = CreateController(
            service: service,
            metadataRepository: new FakeProjectMetadataRepository(mock.ProjectInfo),
            currentUserId: new UserIdentification(masterWithoutMoney.UserId));

        _ = await controller.Edit(ProjectId, new BudgetItemIdentification(ProjectId, 7), CreateForm(expenseId: 7));

        service.Approved.ShouldBeNull();
    }

    [Fact]
    public async Task EditWithoutApprovalResetDoesNotReapproveEvenWithMoneyRights()
    {
        // Переход Rejected → Proposed (и любой без сброса Approved) автоматически не одобряется
        var mock = new MockedProject();
        var service = new FakeExpenseService() { EditApprovalReset = false };
        var controller = CreateController(
            service: service,
            metadataRepository: new FakeProjectMetadataRepository(mock.ProjectInfo),
            currentUserId: new UserIdentification(mock.Master.UserId));

        _ = await controller.Edit(ProjectId, new BudgetItemIdentification(ProjectId, 7), CreateForm(expenseId: 7));

        service.Approved.ShouldBeNull();
    }

    [Fact]
    public async Task SetActualMapsWebDtoToServiceRequest()
    {
        var service = new FakeExpenseService();
        var controller = CreateController(service: service);
        var spentAt = new DateOnly(2026, 2, 15);

        var result = await controller.SetActual(ProjectId, new BudgetItemIdentification(ProjectId, 7), new ExpenseActualDto(2, 1400.10m, spentAt));

        _ = result.ShouldBeOfType<OkResult>();
        var actual = service.ActualSet.ShouldBeOfType<(BudgetItemIdentification Id, BudgetItemActual Actual)>();
        actual.Id.ShouldBe(new BudgetItemIdentification(ProjectId, 7));
        actual.Actual.ShouldBe(new BudgetItemActual(2, 1400.10m, spentAt));
    }

    [Fact]
    public async Task CategoryPathSuggestionsPassesServiceResultThrough()
    {
        var service = new FakeExpenseService { Suggestions = ["Аренда базы", "Транспорт"] };
        var controller = CreateController(service: service);

        var result = await controller.CategoryPathSuggestions(ProjectId);

        service.SuggestionsKind.ShouldBe(BudgetItemKind.Expense);

        result.Result.ShouldBeOfType<OkObjectResult>().Value
            .ShouldBeAssignableTo<IReadOnlyCollection<string>>()!.ShouldBe(["Аренда базы", "Транспорт"]);
    }

    [Fact]
    public async Task ExportReturnsXlsxFileWithExpenses()
    {
        var mock = new MockedProject();
        var masterId = new UserIdentification(mock.Master.UserId);
        var expense = new BudgetItemInfo(
            new BudgetItemIdentification(ProjectId, 7),
            Name: "Аренда столов",
            Description: new MarkdownString("**Договор** с базой"),
            CategoryPath: [new BudgetCategoryBriefInfo(new BudgetCategoryIdentification(ProjectId, 1), "Аренда базы")],
            PlannedQuantity: 10,
            PlannedPrice: 300,
            ActualQuantity: null,
            ActualPrice: null,
            OccurredAt: null,
            State: BudgetItemState.Approved,
            MasterId: masterId,
            CreatedById: masterId,
            Kind: BudgetItemKind.Expense);
        var repository = new FakeBudgetItemRepository { Expenses = [expense] };
        var controller = CreateController(
            repository: repository,
            metadataRepository: new FakeProjectMetadataRepository(mock.ProjectInfo));

        var result = await controller.Export(ProjectId, "xlsx");

        repository.RequestedKind.ShouldBe(BudgetItemKind.Expense);

        var file = result.ShouldBeOfType<FileContentResult>();
        file.ContentType.ShouldBe("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        file.FileDownloadName.ShouldEndWith(".xlsx");
        file.FileDownloadName.ShouldContain("Расходы");
        file.FileContents.Length.ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task ExportReturnsCsvFileWhenRequested()
    {
        var controller = CreateController();

        var result = await controller.Export(ProjectId, "csv");

        var file = result.ShouldBeOfType<FileContentResult>();
        file.ContentType.ShouldBe("text/csv");
        file.FileDownloadName.ShouldEndWith(".csv");
        file.FileDownloadName.ShouldContain("Расходы");
        file.FileContents.Length.ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task ExportWithoutExpensesReturnsNonEmptyXlsx()
    {
        var controller = CreateController();

        var result = await controller.Export(ProjectId, "xlsx");

        var file = result.ShouldBeOfType<FileContentResult>();
        file.FileDownloadName.ShouldEndWith(".xlsx");
        file.FileContents.Length.ShouldBeGreaterThan(0);
    }

    [Fact]
    public void ApproveAndRejectRequireCanManageMoney()
    {
        foreach (var action in new[] { nameof(ExpensesController.Approve), nameof(ExpensesController.Reject) })
        {
            var attribute = typeof(ExpensesController).GetMethod(action)!
                .GetCustomAttributes(typeof(RequireMaster), inherit: false)
                .Single().ShouldBeOfType<RequireMaster>();
            attribute.Policy.ShouldBe($"{nameof(RequireMaster)}__{Permission.CanManageMoney}");
        }
    }

    private static readonly IExportDataService ExportDataService =
        new ServiceCollection().AddJoinExportService().BuildServiceProvider().GetRequiredService<IExportDataService>();

    private static ExpensesController CreateController(
        FakeBudgetItemRepository? repository = null,
        FakeExpenseService? service = null,
        FakeProjectMetadataRepository? metadataRepository = null,
        UserIdentification? currentUserId = null)
        => new(
            repository ?? new FakeBudgetItemRepository(),
            service ?? new FakeExpenseService(),
            new FakeCurrentUserAccessor(currentUserId ?? MasterId),
            metadataRepository ?? new FakeProjectMetadataRepository(new MockedProject().ProjectInfo),
            ExportDataService,
            new StubUriService());

    private sealed class FakeBudgetItemRepository : IBudgetItemRepository
    {
        public IReadOnlyCollection<BudgetItemInfo> Expenses { get; init; } = [];

        public UserIdentification? ByMaster { get; private set; }

        /// <summary>Вид статей, запрошенный последним чтением, — контроллер расходов обязан просить только расходы.</summary>
        public BudgetItemKind? RequestedKind { get; private set; }

        public Task<IReadOnlyCollection<BudgetItemInfo>> GetBudgetItems(ProjectIdentification projectId, BudgetItemKind kind)
        {
            RequestedKind = kind;
            return Task.FromResult(Expenses);
        }

        public Task<IReadOnlyCollection<BudgetItemInfo>> GetBudgetItemsByMaster(ProjectIdentification projectId, UserIdentification masterId, BudgetItemKind kind)
        {
            ByMaster = masterId;
            RequestedKind = kind;
            return Task.FromResult(Expenses);
        }

        public Task<IReadOnlyCollection<BudgetCategoryInfo>> GetCategories(ProjectIdentification projectId, BudgetItemKind kind)
            => throw new NotSupportedException();

        public Task<bool> HasActualExpensesInPeriod(ProjectIdentification projectId, DateTime fromUtc, DateTime toUtc)
            => throw new NotSupportedException();
    }

    private sealed class FakeExpenseService : IBudgetItemService
    {
        public object? Created { get; private set; }

        public object? Edited { get; private set; }

        public object? ActualSet { get; private set; }

        public object? Approved { get; private set; }

        public Task<BudgetItemIdentification> CreateExpense(ProjectIdentification projectId, BudgetItemFields fields)
        {
            Created = (projectId, fields);
            return Task.FromResult(new BudgetItemIdentification(projectId, 42));
        }

        /// <summary>Что сервис возвращает как факт сброса одобрения в EditExpense.</summary>
        public bool EditApprovalReset { get; set; }

        public Task<bool> EditExpense(BudgetItemIdentification expenseId, BudgetItemFields fields)
        {
            Edited = (expenseId, fields);
            return Task.FromResult(EditApprovalReset);
        }

        public Task SetExpenseActual(BudgetItemIdentification expenseId, BudgetItemActual actual)
        {
            ActualSet = (expenseId, actual);
            return Task.CompletedTask;
        }

        public Task ApproveExpense(BudgetItemIdentification expenseId, MarkdownString? comment)
        {
            Approved = (expenseId, comment);
            return Task.CompletedTask;
        }

        public Task RejectExpense(BudgetItemIdentification expenseId, MarkdownString? comment) => throw new NotSupportedException();

        public Task<BudgetItemIdentification> CreateIncome(ProjectIdentification projectId, BudgetItemFields fields) => throw new NotSupportedException();

        public Task EditIncome(BudgetItemIdentification incomeId, BudgetItemFields fields) => throw new NotSupportedException();

        public Task SetIncomeActual(BudgetItemIdentification incomeId, BudgetItemActual actual) => throw new NotSupportedException();

        public Task DeleteIncome(BudgetItemIdentification incomeId) => throw new NotSupportedException();

        public BudgetItemKind? SuggestionsKind { get; private set; }

        public Task<IReadOnlyCollection<string>> LoadCategoryPathSuggestions(ProjectIdentification projectId, BudgetItemKind kind)
        {
            SuggestionsKind = kind;
            return Task.FromResult(Suggestions);
        }

        public IReadOnlyCollection<string> Suggestions { get; init; } = [];
    }

    private sealed class FakeProjectMetadataRepository(ProjectInfo projectInfo) : IProjectMetadataRepository
    {
        public Task<ProjectInfo> GetProjectMetadata(ProjectIdentification projectId, bool ignoreCache = false)
            => Task.FromResult(projectInfo);

        public Task<DomainTypes.ProjectMetadata.ProjectDetails> GetProjectDetails(ProjectInfo projectInfo) => throw new NotSupportedException();

        public void PrimeCache(ProjectInfo projectInfo)
        {
        }
    }

    /// <summary>Ссылки не используются в выгрузке расходов — заглушка, чтобы собрать экспортёр.</summary>
    private sealed class StubUriService : IUriService
    {
        public string Get(ILinkable link) => GetUri(link).ToString();

        public Uri GetUri(ILinkable link) => new("https://joinrpg.ru/");
    }
}
