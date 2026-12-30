using JoinRpg.DataModel;
using JoinRpg.DataModel.Mocks;
using JoinRpg.DomainTypes.Finances;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Services.Impl.Finances;
using JoinRpg.Services.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;

namespace JoinRpg.Services.Impl.Test.Finances;

/// <summary>
/// Юнит-тесты сервиса расходов проекта (ADR030). ТДД: написаны против контракта
/// <see cref="IBudgetItemService"/>, сервис <c>BudgetItemService</c> появится позже.
/// </summary>
public class BudgetItemServiceTest
{
    private readonly MockedProject mock = new();
    private readonly FakeUnitOfWork unitOfWork;
    private readonly FakeProjectMetadataRepository metadataRepository;
    private readonly FakeBudgetItemRepository expenseRepository;

    private readonly List<BudgetItem> expenses = [];
    private readonly List<BudgetCategory> categories = [];
    private readonly List<BudgetItemApproval> approvals = [];

    public BudgetItemServiceTest()
    {
        // Мок проекта по умолчанию имеет ProjectId = 0 — как у несохранённой сущности,
        // поэтому баг «не проставлен ProjectId у расхода» на нём невиден. Задаём ненулевой.
        mock.Project.ProjectId = 4;
        mock.ReInitProjectInfo();
        unitOfWork = new FakeUnitOfWork(mock);
        metadataRepository = new FakeProjectMetadataRepository(mock);
        expenseRepository = new FakeBudgetItemRepository(categories, expenses);
        unitOfWork.UseDbSet<BudgetItem>(expenses);
        unitOfWork.UseDbSet<BudgetCategory>(categories);
        unitOfWork.UseDbSet<BudgetItemApproval>(approvals);
    }

    private ProjectIdentification ProjectId => mock.ProjectInfo.ProjectId;

    private BudgetItemService CreateService(int currentUserId, bool isAdmin = false)
        => new(
            unitOfWork,
            metadataRepository,
            new FakeCurrentUserAccessor(currentUserId, isAdmin),
            expenseRepository,
            new BudgetCategoryResolver(unitOfWork, expenseRepository, NullLogger<BudgetCategoryResolver>.Instance),
            NullLogger<BudgetItemService>.Instance);

    private static BudgetItemFields CreateRequest(
        UserIdentification masterId,
        string categoryPath = "Аренда базы\\Жилые корпуса",
        int plannedQuantity = 2,
        decimal plannedPrice = 5000,
        DateOnly? spentAt = null,
        int? actualQuantity = null,
        decimal? actualPrice = null)
        => new(masterId, "Аренда домика", categoryPath, plannedQuantity, plannedPrice, spentAt, new MarkdownString("Предоплата за август"), actualQuantity, actualPrice);

    private static BudgetItemFields EditRequest(
        UserIdentification masterId,
        string name = "Аренда домика (уточнено)",
        int plannedQuantity = 3,
        decimal plannedPrice = 4500,
        DateOnly? spentAt = null,
        int? actualQuantity = null,
        decimal? actualPrice = null)
        => new(masterId, name, "Аренда базы\\Жилые корпуса", plannedQuantity, plannedPrice, spentAt, new MarkdownString("Уточнено"), actualQuantity, actualPrice);

    /// <summary>Ещё один мастер проекта; метаданные пересобираем, чтобы ACL увидел его.</summary>
    private User CreateMaster(string name = "Master2")
    {
        var master = mock.CreateMaster(name);
        mock.ReInitProjectInfo();
        return master;
    }

    /// <summary>Мастер проекта без права распоряжаться деньгами.</summary>
    private User CreateMasterWithoutMoney(string name = "Безденежный")
    {
        var master = mock.CreateMaster(name);
        mock.Project.ProjectAcls.Single(acl => acl.UserId == master.UserId).CanManageMoney = false;
        mock.ReInitProjectInfo();
        return master;
    }

    private async Task<BudgetItemIdentification> CreateExpenseAsMaster(int currentUserId = 0, int plannedQuantity = 2, decimal plannedPrice = 5000)
    {
        var masterId = currentUserId == 0 ? mock.Master.UserId : currentUserId;
        return await CreateService(masterId).CreateExpense(
            ProjectId,
            CreateRequest(new UserIdentification(masterId), plannedQuantity: plannedQuantity, plannedPrice: plannedPrice));
    }

    [Fact]
    public async Task CreateExpense_CreatesCategoryPathAndSetsProposedState()
    {
        var service = CreateService(mock.Master.UserId);

        var expenseId = await service.CreateExpense(
            ProjectId,
            CreateRequest(new UserIdentification(mock.Master.UserId)));

        var expense = expenses.ShouldHaveSingleItem();
        expenseId.BudgetItemId.ShouldBe(expense.BudgetItemId);
        expense.State.ShouldBe(BudgetItemState.Proposed);
        expense.Kind.ShouldBe(BudgetItemKind.Expense);
        expense.ProjectId.ShouldBe(ProjectId.Value);
        expense.MasterId.ShouldBe(mock.Master.UserId);
        expense.CreatedById.ShouldBe(mock.Master.UserId);
        expense.PlannedQuantity.ShouldBe(2);
        expense.PlannedPrice.ShouldBe(5000);

        categories.Count.ShouldBe(2);
        categories.ShouldAllBe(c => c.Kind == BudgetItemKind.Expense);
        var root = categories.Single(c => c.Name == "Аренда базы");
        var leaf = categories.Single(c => c.Name == "Жилые корпуса");
        root.ParentCategoryId.ShouldBeNull();
        root.ParentCategoryIds.ShouldBeEmpty();
        leaf.ParentCategoryId.ShouldBe(root.BudgetCategoryId);
        leaf.ParentCategoryIds.ShouldBe([root.BudgetCategoryId]);

        // Снапшот пути от корня к листу, по нему грид фильтрует поддерево
        expense.CategoryId.ShouldBe(leaf.BudgetCategoryId);
        expense.CategoryPathIds.ShouldBe([root.BudgetCategoryId, leaf.BudgetCategoryId]);
    }

    [Fact]
    public async Task CreateExpense_PersistsCategoryPathSnapshotsFromResolverContext()
    {
        // Репродюсер бага «подсказки предлагают "Селектел" вместо "Хостинг\Селектел"»: IUnitOfWork —
        // транзиент, поэтому резолвер и сервис получают РАЗНЫЕ DbContext. Резолвер вставляет категории
        // и выставляет снапшоты путей на своём контексте; расход сохраняется на контексте сервиса,
        // который эти категории не трекает. Не сохрани резолвер снапшоты сам — мутации пропадают:
        // в БД FK родителя корректен (задан до вставки), а ParentCategoriesImpl_ListIds пуст.
        var resolverCategories = new List<BudgetCategory>();
        var serviceExpenses = new List<BudgetItem>();
        var resolverUoW = new FakeUnitOfWork(mock);
        resolverUoW.UseDbSet<BudgetCategory>(resolverCategories);
        var serviceUoW = new FakeUnitOfWork(mock);
        serviceUoW.UseDbSet<BudgetItem>(serviceExpenses);

        // «База данных» резолвера — состояние его контекста, зафиксированное при каждом SaveChanges.
        var persistedSnapshots = new Dictionary<int, string>();
        resolverUoW.OnSaveChanges = _ =>
        {
            foreach (var category in resolverCategories)
            {
                persistedSnapshots[category.BudgetCategoryId] = category.ParentCategoriesImpl.ListIds;
            }
        };

        var repository = new FakeBudgetItemRepository(resolverCategories, serviceExpenses);
        var service = new BudgetItemService(
            serviceUoW,
            metadataRepository,
            new FakeCurrentUserAccessor(mock.Master.UserId),
            repository,
            new BudgetCategoryResolver(resolverUoW, repository, NullLogger<BudgetCategoryResolver>.Instance),
            NullLogger<BudgetItemService>.Instance);

        await service.CreateExpense(ProjectId, CreateRequest(new UserIdentification(mock.Master.UserId)));

        var root = resolverCategories.Single(c => c.Name == "Аренда базы");
        var leaf = resolverCategories.Single(c => c.Name == "Жилые корпуса");
        // Снапшот пути листа обязан доехать до «БД», а не остаться только в памяти контекста резолвера.
        persistedSnapshots[leaf.BudgetCategoryId].ShouldBe(root.BudgetCategoryId.ToString());
        persistedSnapshots[root.BudgetCategoryId].ShouldBe("");
    }

    [Fact]
    public async Task LoadCategoryPathSuggestions_ReturnsFullPathsForEveryExpenseNodeSorted()
    {
        var service = CreateService(mock.Master.UserId);
        await CreateExpenseAsMaster();
        await service.CreateExpense(
            ProjectId,
            CreateRequest(new UserIdentification(mock.Master.UserId), categoryPath: "Аренда базы\\Полигон"));
        await service.CreateExpense(
            ProjectId,
            CreateRequest(new UserIdentification(mock.Master.UserId), categoryPath: "Транспорт"));
        // Второй расход в той же категории — подсказка не дублируется
        await service.CreateExpense(
            ProjectId,
            CreateRequest(new UserIdentification(mock.Master.UserId), categoryPath: "Транспорт"));

        var suggestions = await service.LoadCategoryPathSuggestions(ProjectId, BudgetItemKind.Expense);

        // Каждый узел пути — самостоятельный вариант: лист даёт и промежуточные уровни,
        // их тоже можно выбрать в поле «Категория»; сортировка по алфавиту
        suggestions.ShouldBe(["Аренда базы", "Аренда базы\\Жилые корпуса", "Аренда базы\\Полигон", "Транспорт"]);
    }

    [Fact]
    public async Task LoadCategoryPathSuggestions_SkipsRejectedExpensesButKeepsSharedAncestors()
    {
        var service = CreateService(mock.Master.UserId);
        var rejectedExpenseId = await CreateExpenseAsMaster();
        await service.RejectExpense(rejectedExpenseId, null);
        // У «Аренда базы\Жилые корпуса» остаётся только rejected-расход — подсказки нет,
        // но «Аренда базы» остаётся: у неё есть не rejected-расход
        await service.CreateExpense(
            ProjectId,
            CreateRequest(new UserIdentification(mock.Master.UserId), categoryPath: "Аренда базы\\Полигон"));

        var suggestions = await service.LoadCategoryPathSuggestions(ProjectId, BudgetItemKind.Expense);

        suggestions.ShouldBe(["Аренда базы", "Аренда базы\\Полигон"]);
    }

    [Fact]
    public async Task LoadCategoryPathSuggestions_WithoutExpenses_ReturnsEmpty()
    {
        var service = CreateService(mock.Master.UserId);

        var suggestions = await service.LoadCategoryPathSuggestions(ProjectId, BudgetItemKind.Expense);

        suggestions.ShouldBeEmpty();
    }

    [Fact]
    public async Task ApproveExpense_ApprovesAndWritesApprovalRecord()
    {
        var service = CreateService(mock.Master.UserId);
        var expenseId = await CreateExpenseAsMaster();

        await service.ApproveExpense(expenseId, new MarkdownString("Ок"));

        var expense = expenses.ShouldHaveSingleItem();
        expense.State.ShouldBe(BudgetItemState.Approved);
        var approval = approvals.ShouldHaveSingleItem();
        approval.BudgetItemId.ShouldBe(expense.BudgetItemId);
        approval.State.ShouldBe(BudgetItemState.Approved);
        approval.ApprovedById.ShouldBe(mock.Master.UserId);
        approval.Comment.Contents.ShouldBe("Ок");
    }

    [Fact]
    public async Task RejectExpense_RejectsAndWritesApprovalRecord()
    {
        var service = CreateService(mock.Master.UserId);
        var expenseId = await CreateExpenseAsMaster();

        await service.RejectExpense(expenseId, new MarkdownString("Не по смете"));

        var expense = expenses.ShouldHaveSingleItem();
        expense.State.ShouldBe(BudgetItemState.Rejected);
        var approval = approvals.ShouldHaveSingleItem();
        approval.State.ShouldBe(BudgetItemState.Rejected);
        approval.ApprovedById.ShouldBe(mock.Master.UserId);
        approval.Comment.Contents.ShouldBe("Не по смете");
    }

    [Fact]
    public async Task EditExpense_ResetsApprovedExpenseToProposed()
    {
        var service = CreateService(mock.Master.UserId);
        var expenseId = await CreateExpenseAsMaster();
        await service.ApproveExpense(expenseId, null);

        await service.EditExpense(
            expenseId,
            new BudgetItemFields(
                new UserIdentification(mock.Master.UserId),
                "Аренда домика (уточнено)",
                "Аренда базы\\Жилые корпуса",
                3,
                4500,
                null,
                null));

        var expense = expenses.ShouldHaveSingleItem();
        expense.State.ShouldBe(BudgetItemState.Proposed);
        expense.Name.ShouldBe("Аренда домика (уточнено)");
        expense.PlannedQuantity.ShouldBe(3);
        expense.PlannedPrice.ShouldBe(4500);
    }

    [Fact]
    public async Task EditExpense_DecreasesPlannedCost_KeepsApproved()
    {
        var service = CreateService(mock.Master.UserId);
        var expenseId = await CreateExpenseAsMaster();
        await service.ApproveExpense(expenseId, null);

        // 1×5000=5000 меньше прежнего плана 2×5000=10000 — одобрение сохраняется
        await service.EditExpense(
            expenseId,
            EditRequest(new UserIdentification(mock.Master.UserId), plannedQuantity: 1, plannedPrice: 5000));

        var expense = expenses.ShouldHaveSingleItem();
        expense.State.ShouldBe(BudgetItemState.Approved);
        expense.PlannedQuantity.ShouldBe(1);
        expense.PlannedPrice.ShouldBe(5000);
    }

    [Fact]
    public async Task EditExpense_SamePlannedCost_KeepsApproved()
    {
        var service = CreateService(mock.Master.UserId);
        var expenseId = await CreateExpenseAsMaster();
        await service.ApproveExpense(expenseId, null);

        // 2×5000=10000 равно прежнему плану: денежная сторона не изменилась — одобрение сохраняется
        await service.EditExpense(
            expenseId,
            EditRequest(new UserIdentification(mock.Master.UserId), plannedQuantity: 2, plannedPrice: 5000));

        var expense = expenses.ShouldHaveSingleItem();
        expense.State.ShouldBe(BudgetItemState.Approved);
    }

    [Fact]
    public async Task EditExpense_RejectedExpense_ResetsToProposed()
    {
        var service = CreateService(mock.Master.UserId);
        var expenseId = await CreateExpenseAsMaster();
        await service.RejectExpense(expenseId, new MarkdownString("Не по смете"));

        // Отклонённый расход при правке снова уходит на рассмотрение, даже если план уменьшился
        await service.EditExpense(
            expenseId,
            EditRequest(new UserIdentification(mock.Master.UserId), plannedQuantity: 1, plannedPrice: 5000));

        var expense = expenses.ShouldHaveSingleItem();
        expense.State.ShouldBe(BudgetItemState.Proposed);
    }

    [Fact]
    public async Task CreateExpense_WithSpentAt_StoresSpentAt()
    {
        var service = CreateService(mock.Master.UserId);
        var spentAt = new DateOnly(2026, 9, 1);

        await service.CreateExpense(
            ProjectId,
            CreateRequest(new UserIdentification(mock.Master.UserId), spentAt: spentAt));

        expenses.ShouldHaveSingleItem().OccurredAt.ShouldBe(spentAt.ToDateTime(TimeOnly.MinValue));
    }

    [Fact]
    public async Task EditExpense_WithSpentAt_KeepsApprovedWhenPlannedCostNotGrown()
    {
        // Правка с датой при нерастущей стоимости: дата сохраняется, одобрение не сбрасывается
        var service = CreateService(mock.Master.UserId);
        var expenseId = await CreateExpenseAsMaster();
        await service.ApproveExpense(expenseId, null);
        var spentAt = new DateOnly(2026, 9, 2);

        await service.EditExpense(
            expenseId,
            EditRequest(new UserIdentification(mock.Master.UserId), plannedQuantity: 2, plannedPrice: 5000, spentAt: spentAt));

        var expense = expenses.ShouldHaveSingleItem();
        expense.OccurredAt.ShouldBe(spentAt.ToDateTime(TimeOnly.MinValue));
        expense.State.ShouldBe(BudgetItemState.Approved);
    }

    [Fact]
    public async Task EditExpense_WithSpentAt_ResetsToProposedWhenPlannedCostGrows()
    {
        var service = CreateService(mock.Master.UserId);
        var expenseId = await CreateExpenseAsMaster();
        await service.ApproveExpense(expenseId, null);
        var spentAt = new DateOnly(2026, 9, 3);

        // 3×5000=15000 больше прежнего плана 2×5000=10000 — одобрение сбрасывается, дата сохраняется
        await service.EditExpense(
            expenseId,
            EditRequest(new UserIdentification(mock.Master.UserId), plannedQuantity: 3, plannedPrice: 5000, spentAt: spentAt));

        var expense = expenses.ShouldHaveSingleItem();
        expense.OccurredAt.ShouldBe(spentAt.ToDateTime(TimeOnly.MinValue));
        expense.State.ShouldBe(BudgetItemState.Proposed);
    }

    [Fact]
    public async Task EditExpense_WithoutSpentAt_ClearsSpentAt()
    {
        var service = CreateService(mock.Master.UserId);
        var expenseId = await CreateExpenseAsMaster();
        await service.SetExpenseActual(expenseId, new BudgetItemActual(2, 5000, new DateOnly(2026, 9, 1)));
        expenses.ShouldHaveSingleItem().OccurredAt.ShouldNotBeNull();

        await service.EditExpense(
            expenseId,
            EditRequest(new UserIdentification(mock.Master.UserId), plannedQuantity: 2, plannedPrice: 5000));

        expenses.ShouldHaveSingleItem().OccurredAt.ShouldBeNull();
    }

    [Fact]
    public async Task SetExpenseActual_ResetsApprovedExpenseToProposedAndStoresActual()
    {
        var service = CreateService(mock.Master.UserId);
        var expenseId = await CreateExpenseAsMaster();
        await service.ApproveExpense(expenseId, null);

        var spentAt = new DateOnly(2026, 8, 20);
        // 3×5000=15000 больше плана 2×5000=10000 — одобрение сбрасывается
        await service.SetExpenseActual(expenseId, new BudgetItemActual(3, 5000, spentAt));

        var expense = expenses.ShouldHaveSingleItem();
        expense.State.ShouldBe(BudgetItemState.Proposed);
        expense.ActualQuantity.ShouldBe(3);
        expense.ActualPrice.ShouldBe(5000);
        expense.OccurredAt.ShouldBe(spentAt.ToDateTime(TimeOnly.MinValue));
    }

    [Fact]
    public async Task ApproveExpense_WithoutMoneyPermission_ThrowsAndKeepsState()
    {
        var service = CreateService(mock.Master.UserId);
        var expenseId = await CreateExpenseAsMaster();
        // Мастер без права распоряжаться деньгами
        var masterWithoutMoney = mock.CreateMaster("Безденежный");
        mock.Project.ProjectAcls.Single(acl => acl.UserId == masterWithoutMoney.UserId).CanManageMoney = false;
        mock.ReInitProjectInfo();
        var noMoneyService = CreateService(masterWithoutMoney.UserId);

        await Should.ThrowAsync<NoAccessToProjectException>(() => noMoneyService.ApproveExpense(expenseId, new MarkdownString("Ок")));

        expenses.ShouldHaveSingleItem().State.ShouldBe(BudgetItemState.Proposed);
        approvals.ShouldBeEmpty();
    }

    [Fact]
    public async Task CreateExpense_ByPlayerNotInProject_Throws()
    {
        // Player (id 1) не входит в ACL проекта
        var service = CreateService(mock.Player.UserId);

        await Should.ThrowAsync<NoAccessToProjectException>(() => service.CreateExpense(
            ProjectId,
            CreateRequest(new UserIdentification(mock.Player.UserId))));

        expenses.ShouldBeEmpty();
        categories.ShouldBeEmpty();
    }

    [Fact]
    public async Task CreateExpense_WithAnotherMasterId_RecordsThatMaster()
    {
        var service = CreateService(mock.Master.UserId);
        var otherMaster = CreateMaster();

        var expenseId = await service.CreateExpense(
            ProjectId,
            CreateRequest(new UserIdentification(otherMaster.UserId)));

        var expense = expenses.ShouldHaveSingleItem();
        expenseId.BudgetItemId.ShouldBe(expense.BudgetItemId);
        expense.MasterId.ShouldBe(otherMaster.UserId);
        expense.CreatedById.ShouldBe(mock.Master.UserId);
    }

    [Fact]
    public async Task CreateExpense_WithMasterIdOfNonMaster_Throws()
    {
        var service = CreateService(mock.Master.UserId);

        await Should.ThrowAsync<NoAccessToProjectException>(() => service.CreateExpense(
            ProjectId,
            CreateRequest(new UserIdentification(999))));

        expenses.ShouldBeEmpty();
        categories.ShouldBeEmpty();
    }

    [Fact]
    public async Task EditExpense_WithMasterIdOfNonMaster_ThrowsAndKeepsExpense()
    {
        var service = CreateService(mock.Master.UserId);
        var expenseId = await CreateExpenseAsMaster();
        var expense = expenses.ShouldHaveSingleItem();

        await Should.ThrowAsync<NoAccessToProjectException>(() => service.EditExpense(
            expenseId,
            new BudgetItemFields(
                new UserIdentification(999),
                "Новое имя",
                "Аренда базы\\Жилые корпуса",
                3,
                1000,
                null,
                null)));

        expense.Name.ShouldBe("Аренда домика");
        expense.PlannedQuantity.ShouldBe(2);
    }

    [Fact]
    public async Task CreateExpense_WithSamePathInOtherCase_ReusesExistingCategories()
    {
        var service = CreateService(mock.Master.UserId);
        await CreateExpenseAsMaster();

        await service.CreateExpense(
            ProjectId,
            CreateRequest(new UserIdentification(mock.Master.UserId), categoryPath: "аренда базы\\Жилые корпуса"));

        // Новых категорий не создано — путь разрезолвился find-or-create
        categories.Count.ShouldBe(2);
        expenses.Count.ShouldBe(2);
        var secondExpense = expenses[1];
        secondExpense.CategoryPathIds.ShouldBe(expenses[0].CategoryPathIds);
    }

    [Fact]
    public async Task CreateExpense_WithNewLeafUnderExistingRoot_CreatesOnlyLeaf()
    {
        var service = CreateService(mock.Master.UserId);
        await CreateExpenseAsMaster();

        await service.CreateExpense(
            ProjectId,
            CreateRequest(new UserIdentification(mock.Master.UserId), categoryPath: "Аренда базы\\Полигон"));

        // Создан только новый лист, корень переиспользован
        categories.Count.ShouldBe(3);
        var root = categories.Single(c => c.Name == "Аренда базы");
        categories.Single(c => c.Name == "Жилые корпуса");
        var polygon = categories.Single(c => c.Name == "Полигон");
        root.ParentCategoryId.ShouldBeNull();
        root.ParentCategoryIds.ShouldBeEmpty();
        polygon.ParentCategoryId.ShouldBe(root.BudgetCategoryId);
        polygon.ParentCategoryIds.ShouldBe([root.BudgetCategoryId]);

        var secondExpense = expenses[1];
        secondExpense.CategoryId.ShouldBe(polygon.BudgetCategoryId);
        secondExpense.CategoryPathIds.ShouldBe([root.BudgetCategoryId, polygon.BudgetCategoryId]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task CreateExpense_WithEmptyCategoryPath_Throws(string categoryPath)
    {
        var service = CreateService(mock.Master.UserId);

        await Should.ThrowAsync<JoinValidationException>(() => service.CreateExpense(
            ProjectId,
            CreateRequest(new UserIdentification(mock.Master.UserId), categoryPath: categoryPath)));

        expenses.ShouldBeEmpty();
        categories.ShouldBeEmpty();
    }

    [Fact]
    public async Task CreateExpense_WithMessyCategoryPath_NormalizesWithoutDuplicates()
    {
        var service = CreateService(mock.Master.UserId);
        await CreateExpenseAsMaster();

        // Лишние пробелы вокруг сегментов и двойной разделитель
        await service.CreateExpense(
            ProjectId,
            CreateRequest(new UserIdentification(mock.Master.UserId), categoryPath: "  Аренда базы \\ Жилые корпуса "));

        categories.Count.ShouldBe(2);
        expenses.Count.ShouldBe(2);
        expenses[1].CategoryPathIds.ShouldBe(expenses[0].CategoryPathIds);
    }

    [Fact]
    public async Task CreateExpense_WithRepeatedSegmentNameInPath_CreatesDistinctLevels()
    {
        var service = CreateService(mock.Master.UserId);

        await service.CreateExpense(
            ProjectId,
            CreateRequest(new UserIdentification(mock.Master.UserId), categoryPath: "А\\Б\\А"));

        // Три уровня, а не два: повтор имени «А» внутри пути — это лист, а не дубль корня
        categories.Count.ShouldBe(3);
        var rootA = categories.Single(c => c.Name == "А" && c.ParentCategoryId is null);
        var b = categories.Single(c => c.Name == "Б");
        var leafA = categories.Single(c => c.Name == "А" && c.ParentCategoryId is not null);
        b.ParentCategoryId.ShouldBe(rootA.BudgetCategoryId);
        b.ParentCategoryIds.ShouldBe([rootA.BudgetCategoryId]);
        leafA.ParentCategoryId.ShouldBe(b.BudgetCategoryId);
        leafA.ParentCategoryIds.ShouldBe([rootA.BudgetCategoryId, b.BudgetCategoryId]);

        var expense = expenses.ShouldHaveSingleItem();
        expense.CategoryId.ShouldBe(leafA.BudgetCategoryId);
        expense.CategoryPathIds.ShouldBe([rootA.BudgetCategoryId, b.BudgetCategoryId, leafA.BudgetCategoryId]);
    }

    [Fact]
    public async Task EditExpense_WithoutMoneyRights_OwnExpense_Succeeds()
    {
        var owner = CreateMasterWithoutMoney();
        var expenseId = await CreateExpenseAsMaster(owner.UserId);
        var service = CreateService(owner.UserId);

        await service.EditExpense(expenseId, EditRequest(new UserIdentification(owner.UserId)));

        var expense = expenses.ShouldHaveSingleItem();
        expense.Name.ShouldBe("Аренда домика (уточнено)");
        expense.PlannedQuantity.ShouldBe(3);
        expense.PlannedPrice.ShouldBe(4500);
    }

    [Fact]
    public async Task EditExpense_WithoutMoneyRights_CreatedByHimButMasteredByOther_Succeeds()
    {
        var creator = CreateMasterWithoutMoney();
        // creator заводит расход, понесённый главным мастером: мастер — другой, автор — он
        var expenseId = await CreateService(creator.UserId).CreateExpense(
            ProjectId,
            CreateRequest(new UserIdentification(mock.Master.UserId)));
        var service = CreateService(creator.UserId);

        await service.EditExpense(expenseId, EditRequest(new UserIdentification(mock.Master.UserId)));

        var expense = expenses.ShouldHaveSingleItem();
        expense.MasterId.ShouldBe(mock.Master.UserId);
        expense.Name.ShouldBe("Аренда домика (уточнено)");
    }

    [Fact]
    public async Task EditExpense_WithoutMoneyRights_ForeignExpense_ThrowsAndKeepsExpense()
    {
        var owner = CreateMasterWithoutMoney();
        var expenseId = await CreateExpenseAsMaster(owner.UserId);
        var foreign = CreateMasterWithoutMoney("Чужой");
        var service = CreateService(foreign.UserId);

        await Should.ThrowAsync<NoAccessToProjectException>(() => service.EditExpense(
            expenseId,
            EditRequest(new UserIdentification(owner.UserId))));

        var expense = expenses.ShouldHaveSingleItem();
        expense.Name.ShouldBe("Аренда домика");
        expense.PlannedQuantity.ShouldBe(2);
        expense.PlannedPrice.ShouldBe(5000);
    }

    [Fact]
    public async Task EditExpense_WithoutMoneyRights_ReassignMaster_ThrowsAndKeepsMaster()
    {
        var owner = CreateMasterWithoutMoney();
        var expenseId = await CreateExpenseAsMaster(owner.UserId);
        var other = CreateMaster();
        var service = CreateService(owner.UserId);

        await Should.ThrowAsync<NoAccessToProjectException>(() => service.EditExpense(
            expenseId,
            EditRequest(new UserIdentification(other.UserId))));

        expenses.ShouldHaveSingleItem().MasterId.ShouldBe(owner.UserId);
    }

    [Fact]
    public async Task EditExpense_WithMoneyRights_EditsForeignAndReassignsMaster()
    {
        var owner = CreateMasterWithoutMoney();
        var expenseId = await CreateExpenseAsMaster(owner.UserId);
        var newMaster = CreateMaster("Master3");
        // Главный мастер — с CanManageMoney, чужой расход и смена мастера ему доступны
        var service = CreateService(mock.Master.UserId);

        await service.EditExpense(expenseId, EditRequest(new UserIdentification(newMaster.UserId)));

        var expense = expenses.ShouldHaveSingleItem();
        expense.MasterId.ShouldBe(newMaster.UserId);
        expense.Name.ShouldBe("Аренда домика (уточнено)");
    }

    [Fact]
    public async Task SetExpenseActual_WithoutMoneyRights_OwnExpense_Succeeds()
    {
        var owner = CreateMasterWithoutMoney();
        var expenseId = await CreateExpenseAsMaster(owner.UserId);
        var service = CreateService(owner.UserId);

        await service.SetExpenseActual(expenseId, new BudgetItemActual(2, 4800, new DateOnly(2026, 8, 20)));

        var expense = expenses.ShouldHaveSingleItem();
        expense.ActualQuantity.ShouldBe(2);
        expense.ActualPrice.ShouldBe(4800);
    }

    [Fact]
    public async Task SetExpenseActual_WithoutMoneyRights_ForeignExpense_ThrowsAndKeepsActual()
    {
        var owner = CreateMasterWithoutMoney();
        var expenseId = await CreateExpenseAsMaster(owner.UserId);
        var foreign = CreateMasterWithoutMoney("Чужой");
        var service = CreateService(foreign.UserId);

        await Should.ThrowAsync<NoAccessToProjectException>(() => service.SetExpenseActual(
            expenseId,
            new BudgetItemActual(2, 4800, new DateOnly(2026, 8, 20))));

        var expense = expenses.ShouldHaveSingleItem();
        expense.ActualQuantity.ShouldBeNull();
        expense.ActualPrice.ShouldBeNull();
    }

    [Fact]
    public async Task SetExpenseActual_DecreasesApprovedActual_KeepsApproved()
    {
        var service = CreateService(mock.Master.UserId);
        var expenseId = await CreateExpenseAsMaster(plannedQuantity: 1, plannedPrice: 500);
        await service.ApproveExpense(expenseId, null);
        // 5×200=1000 больше плана 500 — согласование сбросилось, одобряем повторно
        await service.SetExpenseActual(expenseId, new BudgetItemActual(5, 200, new DateOnly(2026, 8, 20)));
        expenses.ShouldHaveSingleItem().State.ShouldBe(BudgetItemState.Proposed);
        await service.ApproveExpense(expenseId, null);

        await service.SetExpenseActual(expenseId, new BudgetItemActual(4, 200, new DateOnly(2026, 8, 21)));

        expenses.ShouldHaveSingleItem().State.ShouldBe(BudgetItemState.Approved);
    }

    [Fact]
    public async Task SetExpenseActual_WithinPlannedCost_KeepsApproved()
    {
        var service = CreateService(mock.Master.UserId);
        var expenseId = await CreateExpenseAsMaster(plannedQuantity: 3, plannedPrice: 100);
        await service.ApproveExpense(expenseId, null);

        // Факта не было; 2×100=200 меньше плана 3×100=300
        await service.SetExpenseActual(expenseId, new BudgetItemActual(2, 100, new DateOnly(2026, 8, 20)));

        expenses.ShouldHaveSingleItem().State.ShouldBe(BudgetItemState.Approved);
    }

    [Fact]
    public async Task SetExpenseActual_ExceedsPlannedCost_ResetsToProposed()
    {
        var service = CreateService(mock.Master.UserId);
        var expenseId = await CreateExpenseAsMaster(plannedQuantity: 1, plannedPrice: 100);
        await service.ApproveExpense(expenseId, null);

        await service.SetExpenseActual(expenseId, new BudgetItemActual(5, 100, new DateOnly(2026, 8, 20)));

        expenses.ShouldHaveSingleItem().State.ShouldBe(BudgetItemState.Proposed);
    }

    [Fact]
    public async Task SetExpenseActual_GrowsApprovedActual_ResetsToProposed()
    {
        var service = CreateService(mock.Master.UserId);
        var expenseId = await CreateExpenseAsMaster(plannedQuantity: 1, plannedPrice: 500);
        await service.ApproveExpense(expenseId, null);
        await service.SetExpenseActual(expenseId, new BudgetItemActual(5, 200, new DateOnly(2026, 8, 20)));
        expenses.ShouldHaveSingleItem().State.ShouldBe(BudgetItemState.Proposed);
        await service.ApproveExpense(expenseId, null);

        // 6×200=1200 больше предыдущего одобренного факта 5×200=1000
        await service.SetExpenseActual(expenseId, new BudgetItemActual(6, 200, new DateOnly(2026, 8, 21)));

        expenses.ShouldHaveSingleItem().State.ShouldBe(BudgetItemState.Proposed);
    }

    [Fact]
    public async Task SetExpenseActual_SameCostAsApprovedActual_KeepsApproved()
    {
        var service = CreateService(mock.Master.UserId);
        var expenseId = await CreateExpenseAsMaster(plannedQuantity: 1, plannedPrice: 500);
        await service.ApproveExpense(expenseId, null);
        // 5×200=1000 выше плана 500 — согласование сбросилось, одобряем повторно
        await service.SetExpenseActual(expenseId, new BudgetItemActual(5, 200, new DateOnly(2026, 8, 20)));
        expenses.ShouldHaveSingleItem().State.ShouldBe(BudgetItemState.Proposed);
        await service.ApproveExpense(expenseId, null);

        // Та же сумма, не выше прежнего факта — одобрение сохраняется
        await service.SetExpenseActual(expenseId, new BudgetItemActual(5, 200, new DateOnly(2026, 8, 21)));

        expenses.ShouldHaveSingleItem().State.ShouldBe(BudgetItemState.Approved);
    }

    [Fact]
    public async Task SetExpenseActual_EqualsPlannedCost_KeepsApproved()
    {
        var service = CreateService(mock.Master.UserId);
        var expenseId = await CreateExpenseAsMaster();
        await service.ApproveExpense(expenseId, null);

        // Факт, равный плану (2×5000 = 2×5000), сброса не требует
        await service.SetExpenseActual(expenseId, new BudgetItemActual(2, 5000, new DateOnly(2026, 8, 20)));

        expenses.ShouldHaveSingleItem().State.ShouldBe(BudgetItemState.Approved);
    }

    [Fact]
    public async Task CreateExpense_WithActual_StoresActual()
    {
        var service = CreateService(mock.Master.UserId);

        await service.CreateExpense(
            ProjectId,
            CreateRequest(new UserIdentification(mock.Master.UserId), actualQuantity: 2, actualPrice: 4800));

        var expense = expenses.ShouldHaveSingleItem();
        expense.ActualQuantity.ShouldBe(2);
        expense.ActualPrice.ShouldBe(4800);
    }

    [Theory]
    [InlineData(2, null)]
    [InlineData(null, 4800)]
    public async Task CreateExpense_WithPartialActual_Throws(int? actualQuantity, int? actualPrice)
    {
        var service = CreateService(mock.Master.UserId);

        await Should.ThrowAsync<JoinValidationException>(() => service.CreateExpense(
            ProjectId,
            CreateRequest(new UserIdentification(mock.Master.UserId), actualQuantity: actualQuantity, actualPrice: actualPrice)));

        expenses.ShouldBeEmpty();
    }

    [Fact]
    public async Task EditExpense_WithActual_StoresActual()
    {
        var service = CreateService(mock.Master.UserId);
        var expenseId = await CreateExpenseAsMaster();

        await service.EditExpense(
            expenseId,
            EditRequest(new UserIdentification(mock.Master.UserId), plannedQuantity: 2, plannedPrice: 5000, actualQuantity: 3, actualPrice: 4500));

        var expense = expenses.ShouldHaveSingleItem();
        expense.ActualQuantity.ShouldBe(3);
        expense.ActualPrice.ShouldBe(4500);
    }

    [Fact]
    public async Task EditExpense_WithoutActual_ClearsActual()
    {
        var service = CreateService(mock.Master.UserId);
        var expenseId = await CreateExpenseAsMaster();
        await service.SetExpenseActual(expenseId, new BudgetItemActual(2, 5000, new DateOnly(2026, 9, 1)));
        expenses.ShouldHaveSingleItem().ActualQuantity.ShouldNotBeNull();

        await service.EditExpense(
            expenseId,
            EditRequest(new UserIdentification(mock.Master.UserId), plannedQuantity: 2, plannedPrice: 5000));

        var expense = expenses.ShouldHaveSingleItem();
        expense.ActualQuantity.ShouldBeNull();
        expense.ActualPrice.ShouldBeNull();
    }

    [Theory]
    [InlineData(2, null)]
    [InlineData(null, 4500)]
    public async Task EditExpense_WithPartialActual_Throws(int? actualQuantity, int? actualPrice)
    {
        var service = CreateService(mock.Master.UserId);
        var expenseId = await CreateExpenseAsMaster();

        await Should.ThrowAsync<JoinValidationException>(() => service.EditExpense(
            expenseId,
            EditRequest(new UserIdentification(mock.Master.UserId), plannedQuantity: 2, plannedPrice: 5000, actualQuantity: actualQuantity, actualPrice: actualPrice)));

        var expense = expenses.ShouldHaveSingleItem();
        expense.ActualQuantity.ShouldBeNull();
        expense.ActualPrice.ShouldBeNull();
    }

    [Fact]
    public async Task EditExpense_WithinPlannedCost_KeepsApproved()
    {
        // Правила сброса — те же, что у SetExpenseActual: факт без роста одобрение сохраняет
        var service = CreateService(mock.Master.UserId);
        var expenseId = await CreateExpenseAsMaster(plannedQuantity: 3, plannedPrice: 100);
        await service.ApproveExpense(expenseId, null);

        // Факта не было; 2×100=200 меньше плана 3×100=300; план не меняем
        await service.EditExpense(
            expenseId,
            EditRequest(new UserIdentification(mock.Master.UserId), plannedQuantity: 3, plannedPrice: 100, actualQuantity: 2, actualPrice: 100));

        var expense = expenses.ShouldHaveSingleItem();
        expense.State.ShouldBe(BudgetItemState.Approved);
        expense.ActualQuantity.ShouldBe(2);
        expense.ActualPrice.ShouldBe(100);
    }

    [Fact]
    public async Task EditExpense_ExceedsPlannedCost_ResetsToProposed()
    {
        var service = CreateService(mock.Master.UserId);
        var expenseId = await CreateExpenseAsMaster(plannedQuantity: 1, plannedPrice: 100);
        await service.ApproveExpense(expenseId, null);
        // 5×100=500 больше плана 1×100=100 — одобрение сбрасывается, план не меняем
        await service.EditExpense(
            expenseId,
            EditRequest(new UserIdentification(mock.Master.UserId), plannedQuantity: 1, plannedPrice: 100, actualQuantity: 5, actualPrice: 100));

        var expense = expenses.ShouldHaveSingleItem();
        expense.State.ShouldBe(BudgetItemState.Proposed);
        expense.ActualQuantity.ShouldBe(5);
        expense.ActualPrice.ShouldBe(100);
    }

    [Fact]
    public async Task EditExpense_GrowsApprovedActual_ResetsToProposed()
    {
        var service = CreateService(mock.Master.UserId);
        var expenseId = await CreateExpenseAsMaster(plannedQuantity: 1, plannedPrice: 500);
        await service.ApproveExpense(expenseId, null);
        await service.SetExpenseActual(expenseId, new BudgetItemActual(5, 200, new DateOnly(2026, 8, 20)));
        expenses.ShouldHaveSingleItem().State.ShouldBe(BudgetItemState.Proposed);
        await service.ApproveExpense(expenseId, null);

        // 6×200=1200 больше предыдущего одобренного факта 5×200=1000
        await service.EditExpense(
            expenseId,
            EditRequest(new UserIdentification(mock.Master.UserId), plannedQuantity: 1, plannedPrice: 500, actualQuantity: 6, actualPrice: 200));

        expenses.ShouldHaveSingleItem().State.ShouldBe(BudgetItemState.Proposed);
    }

    [Fact]
    public async Task EditExpense_DecreasesApprovedActual_KeepsApproved()
    {
        var service = CreateService(mock.Master.UserId);
        var expenseId = await CreateExpenseAsMaster(plannedQuantity: 1, plannedPrice: 500);
        await service.ApproveExpense(expenseId, null);
        // 5×200=1000 больше плана 500 — согласование сбросилось, одобряем повторно
        await service.SetExpenseActual(expenseId, new BudgetItemActual(5, 200, new DateOnly(2026, 8, 20)));
        expenses.ShouldHaveSingleItem().State.ShouldBe(BudgetItemState.Proposed);
        await service.ApproveExpense(expenseId, null);

        // 4×200=800 меньше прежнего факта 1000 — одобрение сохраняется
        await service.EditExpense(
            expenseId,
            EditRequest(new UserIdentification(mock.Master.UserId), plannedQuantity: 1, plannedPrice: 500, actualQuantity: 4, actualPrice: 200));

        expenses.ShouldHaveSingleItem().State.ShouldBe(BudgetItemState.Approved);
    }

    [Fact]
    public async Task EditExpense_UnchangedActual_KeepsApproved()
    {
        // Approved с фактом, равным плану (штатно после автозаполнения плана и молчаливого одобрения):
        // правка текста с пересланной той же парой факта одобрение не сбрасывает
        var service = CreateService(mock.Master.UserId);
        var expenseId = await CreateExpenseAsMaster();
        await service.SetExpenseActual(expenseId, new BudgetItemActual(2, 5000, new DateOnly(2026, 8, 20)));
        // Факт, равный плану, сброса не требует; одобряем, чтобы проверить правку текста
        expenses.ShouldHaveSingleItem().State.ShouldBe(BudgetItemState.Proposed);
        await service.ApproveExpense(expenseId, null);

        await service.EditExpense(
            expenseId,
            EditRequest(new UserIdentification(mock.Master.UserId), plannedQuantity: 2, plannedPrice: 5000, actualQuantity: 2, actualPrice: 5000));

        var expense = expenses.ShouldHaveSingleItem();
        expense.State.ShouldBe(BudgetItemState.Approved);
        expense.Name.ShouldBe("Аренда домика (уточнено)");
    }

    [Fact]
    public async Task EditExpense_SameCostAsApprovedActual_KeepsApproved()
    {
        // Сумма нового факта равна прежнему одобренному и выше плана, но сам факт не вырос
        // (пара изменилась, сумма прежняя) — одобрение сохраняется
        var service = CreateService(mock.Master.UserId);
        var expenseId = await CreateExpenseAsMaster(plannedQuantity: 1, plannedPrice: 500);
        await service.ApproveExpense(expenseId, null);
        // 5×200=1000 выше плана 500 — согласование сбросилось, одобряем повторно
        await service.SetExpenseActual(expenseId, new BudgetItemActual(5, 200, new DateOnly(2026, 8, 20)));
        expenses.ShouldHaveSingleItem().State.ShouldBe(BudgetItemState.Proposed);
        await service.ApproveExpense(expenseId, null);

        // 2×500=1000 — ровно прежний факт 5×200=1000, но выше плана не поднялись
        await service.EditExpense(
            expenseId,
            EditRequest(new UserIdentification(mock.Master.UserId), plannedQuantity: 1, plannedPrice: 500, actualQuantity: 2, actualPrice: 500));

        expenses.ShouldHaveSingleItem().State.ShouldBe(BudgetItemState.Approved);
    }

    [Fact]
    public async Task EditExpense_ActualEqualsPlan_KeepsApproved()
    {
        var service = CreateService(mock.Master.UserId);
        var expenseId = await CreateExpenseAsMaster();
        await service.ApproveExpense(expenseId, null);

        // Факт, появившийся через общую форму и равный плану (2×5000), сброса не требует
        await service.EditExpense(
            expenseId,
            EditRequest(new UserIdentification(mock.Master.UserId), plannedQuantity: 2, plannedPrice: 5000, actualQuantity: 2, actualPrice: 5000));

        expenses.ShouldHaveSingleItem().State.ShouldBe(BudgetItemState.Approved);
    }

    [Fact]
    public async Task EditExpense_GrowsActualAboveResultingPlan_ResetsToProposed()
    {
        // Совмещённая правка: план вниз (300 → 100), факт вверх, но выше результирующего плана —
        // инвариант «Approved ⇒ факт ниже плана либо снижен» одобрение не сохраняет
        var service = CreateService(mock.Master.UserId);
        var expenseId = await CreateExpenseAsMaster(plannedQuantity: 3, plannedPrice: 100);
        await service.ApproveExpense(expenseId, null);

        await service.EditExpense(
            expenseId,
            EditRequest(new UserIdentification(mock.Master.UserId), plannedQuantity: 1, plannedPrice: 100, actualQuantity: 2, actualPrice: 100));

        var expense = expenses.ShouldHaveSingleItem();
        expense.State.ShouldBe(BudgetItemState.Proposed);
        expense.ActualQuantity.ShouldBe(2);
        expense.ActualPrice.ShouldBe(100);
    }

    [Fact]
    public async Task SetExpenseActual_KopeckExceedOfPlannedCost_ResetsToProposed()
    {
        // План 1×100 = 100; факт 1×100,10 = 100,10 больше плана на копейку — одобрение сбрасывается.
        // С целыми рублями такой случай был невозможен.
        var service = CreateService(mock.Master.UserId);
        var expenseId = await CreateExpenseAsMaster(plannedQuantity: 1, plannedPrice: 100);
        await service.ApproveExpense(expenseId, null);
        await service.SetExpenseActual(expenseId, new BudgetItemActual(1, 100.10m, new DateOnly(2026, 8, 20)));

        var expense = expenses.ShouldHaveSingleItem();
        expense.State.ShouldBe(BudgetItemState.Proposed);
        expense.ActualPrice.ShouldBe(100.10m);
    }

    [Fact]
    public async Task EditExpense_SameKopeckPlannedCost_KeepsApproved()
    {
        var service = CreateService(mock.Master.UserId);
        var expenseId = await CreateExpenseAsMaster(plannedQuantity: 3, plannedPrice: 49.90m);
        await service.ApproveExpense(expenseId, null);

        // Тот же план с копейками (149,70) — денежная сторона не изменилась, одобрение сохраняется
        await service.EditExpense(
            expenseId,
            EditRequest(new UserIdentification(mock.Master.UserId), plannedQuantity: 3, plannedPrice: 49.90m));

        var expense = expenses.ShouldHaveSingleItem();
        expense.State.ShouldBe(BudgetItemState.Approved);
        expense.PlannedPrice.ShouldBe(49.90m);
    }

    [Fact]
    public async Task EditExpense_PlannedCostGrows_ReturnsApprovalReset()
    {
        var service = CreateService(mock.Master.UserId);
        var expenseId = await CreateExpenseAsMaster();
        await service.ApproveExpense(expenseId, null);

        // 3×4500=13500 больше прежнего плана 2×5000=10000 — одобрение сброшено, флаг выставлен
        var approvalReset = await service.EditExpense(
            expenseId,
            EditRequest(new UserIdentification(mock.Master.UserId)));

        approvalReset.ShouldBeTrue();
        expenses.ShouldHaveSingleItem().State.ShouldBe(BudgetItemState.Proposed);
    }

    [Fact]
    public async Task EditExpense_ActualAppearsAbovePlan_ReturnsApprovalReset()
    {
        var service = CreateService(mock.Master.UserId);
        var expenseId = await CreateExpenseAsMaster(plannedQuantity: 1, plannedPrice: 100);
        await service.ApproveExpense(expenseId, null);

        // Факта не было; 5×100=500 выше плана 1×100=100 — одобрение сброшено
        var approvalReset = await service.EditExpense(
            expenseId,
            EditRequest(new UserIdentification(mock.Master.UserId), plannedQuantity: 1, plannedPrice: 100, actualQuantity: 5, actualPrice: 100));

        approvalReset.ShouldBeTrue();
        expenses.ShouldHaveSingleItem().State.ShouldBe(BudgetItemState.Proposed);
    }

    [Fact]
    public async Task EditExpense_OnlyTextChanged_ReturnsNoApprovalReset()
    {
        var service = CreateService(mock.Master.UserId);
        var expenseId = await CreateExpenseAsMaster();
        await service.ApproveExpense(expenseId, null);

        // План и факт (отсутствующий) не менялись — одобрение сохранилось, флаг не выставлен
        var approvalReset = await service.EditExpense(
            expenseId,
            EditRequest(new UserIdentification(mock.Master.UserId), plannedQuantity: 2, plannedPrice: 5000));

        approvalReset.ShouldBeFalse();
        expenses.ShouldHaveSingleItem().State.ShouldBe(BudgetItemState.Approved);
    }

    [Fact]
    public async Task EditExpense_RejectedExpense_ReturnsNoApprovalReset()
    {
        // Переход Rejected → Proposed — не сброс Approved, флаг не выставляется
        var service = CreateService(mock.Master.UserId);
        var expenseId = await CreateExpenseAsMaster();
        await service.RejectExpense(expenseId, new MarkdownString("Не по смете"));

        var approvalReset = await service.EditExpense(
            expenseId,
            EditRequest(new UserIdentification(mock.Master.UserId), plannedQuantity: 2, plannedPrice: 5000));

        approvalReset.ShouldBeFalse();
        expenses.ShouldHaveSingleItem().State.ShouldBe(BudgetItemState.Proposed);
    }

    #region Доходы (ADR033)

    private static BudgetItemFields CreateIncomeRequest(
        UserIdentification masterId,
        string categoryPath = "Спонсоры\\Магазины",
        int? actualQuantity = null,
        decimal? actualPrice = null)
        => new(masterId, "Спонсорский взнос", categoryPath, 1, 10000, null, new MarkdownString("От магазина"), actualQuantity, actualPrice);

    private static BudgetItemFields EditIncomeRequest(
        UserIdentification masterId,
        string categoryPath = "Спонсоры\\Магазины",
        int? actualQuantity = null,
        decimal? actualPrice = null)
        => new(masterId, "Спонсорский взнос (уточнено)", categoryPath, 2, 7000, new DateOnly(2026, 9, 1), null, actualQuantity, actualPrice);

    private static readonly BudgetItemActual ActualIncome = new(1, 9000, new DateOnly(2026, 8, 20));

    private async Task<BudgetItemIdentification> CreateIncomeAsMaster(int masterId)
        => await CreateService(masterId).CreateIncome(ProjectId, CreateIncomeRequest(new UserIdentification(masterId)));

    /// <summary>Отбирает у мастера право распоряжаться деньгами (например, после того как он завёл доход).</summary>
    private void RevokeMoney(User master)
    {
        mock.Project.ProjectAcls.Single(acl => acl.UserId == master.UserId).CanManageMoney = false;
        mock.ReInitProjectInfo();
    }

    [Fact]
    public async Task CreateIncome_OwnWithoutMoneyRights_CreatesApprovedIncomeInIncomeTree()
    {
        var master = CreateMasterWithoutMoney();

        var incomeId = await CreateService(master.UserId).CreateIncome(
            ProjectId,
            CreateIncomeRequest(new UserIdentification(master.UserId)));

        var income = expenses.ShouldHaveSingleItem();
        incomeId.BudgetItemId.ShouldBe(income.BudgetItemId);
        income.Kind.ShouldBe(BudgetItemKind.Income);
        income.State.ShouldBe(BudgetItemState.Approved);
        income.MasterId.ShouldBe(master.UserId);
        income.CreatedById.ShouldBe(master.UserId);
        income.PlannedQuantity.ShouldBe(1);
        income.PlannedPrice.ShouldBe(10000);
        income.ActualQuantity.ShouldBeNull();
        categories.Count.ShouldBe(2);
        categories.ShouldAllBe(c => c.Kind == BudgetItemKind.Income);
        income.CategoryPathIds.ShouldBe(categories.Select(c => c.BudgetCategoryId).ToArray());
        // Согласования у дохода нет — истории при создании тоже
        approvals.ShouldBeEmpty();
    }

    [Fact]
    public async Task CreateIncome_ForOtherMasterWithoutMoneyRights_Throws()
    {
        var master = CreateMasterWithoutMoney();

        await Should.ThrowAsync<NoAccessToProjectException>(() => CreateService(master.UserId).CreateIncome(
            ProjectId,
            CreateIncomeRequest(new UserIdentification(mock.Master.UserId))));

        expenses.ShouldBeEmpty();
        categories.ShouldBeEmpty();
    }

    [Fact]
    public async Task CreateIncome_ForOtherMasterWithMoneyRights_RecordsThatMaster()
    {
        var other = CreateMasterWithoutMoney();

        await CreateService(mock.Master.UserId).CreateIncome(
            ProjectId,
            CreateIncomeRequest(new UserIdentification(other.UserId)));

        var income = expenses.ShouldHaveSingleItem();
        income.MasterId.ShouldBe(other.UserId);
        income.CreatedById.ShouldBe(mock.Master.UserId);
        income.State.ShouldBe(BudgetItemState.Approved);
    }

    [Fact]
    public async Task CreateIncome_WithMasterIdOfNonMaster_Throws()
    {
        await Should.ThrowAsync<NoAccessToProjectException>(() => CreateService(mock.Master.UserId).CreateIncome(
            ProjectId,
            CreateIncomeRequest(new UserIdentification(999))));

        expenses.ShouldBeEmpty();
    }

    [Fact]
    public async Task CreateIncome_ByPlayerNotInProject_Throws()
    {
        await Should.ThrowAsync<NoAccessToProjectException>(() => CreateService(mock.Player.UserId).CreateIncome(
            ProjectId,
            CreateIncomeRequest(new UserIdentification(mock.Player.UserId))));

        expenses.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(1, null)]
    [InlineData(null, 100)]
    public async Task CreateIncome_WithPartialActual_Throws(int? actualQuantity, int? actualPrice)
    {
        await Should.ThrowAsync<JoinValidationException>(() => CreateService(mock.Master.UserId).CreateIncome(
            ProjectId,
            CreateIncomeRequest(new UserIdentification(mock.Master.UserId), actualQuantity: actualQuantity, actualPrice: actualPrice)));

        expenses.ShouldBeEmpty();
    }

    [Fact]
    public async Task CreateIncome_WithActual_StoresActual()
    {
        await CreateService(mock.Master.UserId).CreateIncome(
            ProjectId,
            CreateIncomeRequest(new UserIdentification(mock.Master.UserId), actualQuantity: 1, actualPrice: 9500));

        var income = expenses.ShouldHaveSingleItem();
        income.ActualQuantity.ShouldBe(1);
        income.ActualPrice.ShouldBe(9500);
        income.State.ShouldBe(BudgetItemState.Approved);
    }

    [Fact]
    public async Task CreateIncome_OwnWithActualWithoutMoneyRights_StoresActualAndForbidsSecondActual()
    {
        var master = CreateMasterWithoutMoney();
        var service = CreateService(master.UserId);

        var incomeId = await service.CreateIncome(
            ProjectId,
            CreateIncomeRequest(new UserIdentification(master.UserId), actualQuantity: 1, actualPrice: 9500));

        var income = expenses.ShouldHaveSingleItem();
        income.ActualQuantity.ShouldBe(1);
        income.ActualPrice.ShouldBe(9500);
        _ = await Should.ThrowAsync<NoAccessToProjectException>(() => service.SetIncomeActual(incomeId, ActualIncome));
    }

    [Fact]
    public async Task SetIncomeActual_OwnWithoutActualWithoutMoneyRights_StoresActualAndKeepsApproved()
    {
        var master = CreateMasterWithoutMoney();
        var incomeId = await CreateIncomeAsMaster(master.UserId);

        await CreateService(master.UserId).SetIncomeActual(incomeId, ActualIncome);

        var income = expenses.ShouldHaveSingleItem();
        income.ActualQuantity.ShouldBe(1);
        income.ActualPrice.ShouldBe(9000);
        income.OccurredAt.ShouldBe(new DateTime(2026, 8, 20));
        income.State.ShouldBe(BudgetItemState.Approved);
        approvals.ShouldBeEmpty();
    }

    [Fact]
    public async Task SetIncomeActual_SecondTimeWithoutMoneyRights_ThrowsAndKeepsActual()
    {
        var master = CreateMasterWithoutMoney();
        var incomeId = await CreateIncomeAsMaster(master.UserId);
        var service = CreateService(master.UserId);
        await service.SetIncomeActual(incomeId, ActualIncome);

        // Уже записанный факт мастер без права на деньги изменить не может (ADR033 §4)
        await Should.ThrowAsync<NoAccessToProjectException>(() => service.SetIncomeActual(
            incomeId,
            new BudgetItemActual(1, 1, new DateOnly(2026, 8, 21))));

        var income = expenses.ShouldHaveSingleItem();
        income.ActualPrice.ShouldBe(9000);
        income.OccurredAt.ShouldBe(new DateTime(2026, 8, 20));
    }

    [Fact]
    public async Task SetIncomeActual_ForeignIncomeWithoutMoneyRights_Throws()
    {
        var owner = CreateMasterWithoutMoney();
        var incomeId = await CreateIncomeAsMaster(owner.UserId);
        var foreign = CreateMasterWithoutMoney("Чужой");

        await Should.ThrowAsync<NoAccessToProjectException>(() => CreateService(foreign.UserId).SetIncomeActual(incomeId, ActualIncome));

        expenses.ShouldHaveSingleItem().ActualQuantity.ShouldBeNull();
    }

    [Fact]
    public async Task SetIncomeActual_AuthorNotMasterWithoutMoneyRights_Throws()
    {
        // Автор завёл доход на другого мастера, пока у него было право на деньги, потом право отобрали:
        // авторство прав на доход не даёт (в отличие от расходов)
        var author = CreateMaster("Автор");
        var owner = CreateMasterWithoutMoney();
        var incomeId = await CreateService(author.UserId).CreateIncome(
            ProjectId,
            CreateIncomeRequest(new UserIdentification(owner.UserId)));
        RevokeMoney(author);

        await Should.ThrowAsync<NoAccessToProjectException>(() => CreateService(author.UserId).SetIncomeActual(incomeId, ActualIncome));
        await Should.ThrowAsync<NoAccessToProjectException>(() => CreateService(author.UserId).EditIncome(
            incomeId,
            EditIncomeRequest(new UserIdentification(owner.UserId))));
        await Should.ThrowAsync<NoAccessToProjectException>(() => CreateService(author.UserId).DeleteIncome(incomeId));

        var income = expenses.ShouldHaveSingleItem();
        income.CreatedById.ShouldBe(author.UserId);
        income.ActualQuantity.ShouldBeNull();
        income.Name.ShouldBe("Спонсорский взнос");
        income.State.ShouldBe(BudgetItemState.Approved);
    }

    [Fact]
    public async Task SetIncomeActual_WithMoneyRights_OverwritesForeignActual()
    {
        var owner = CreateMasterWithoutMoney();
        var incomeId = await CreateIncomeAsMaster(owner.UserId);
        await CreateService(owner.UserId).SetIncomeActual(incomeId, ActualIncome);

        await CreateService(mock.Master.UserId).SetIncomeActual(incomeId, new BudgetItemActual(2, 4000, new DateOnly(2026, 8, 25)));

        var income = expenses.ShouldHaveSingleItem();
        income.ActualQuantity.ShouldBe(2);
        income.ActualPrice.ShouldBe(4000);
        income.State.ShouldBe(BudgetItemState.Approved);
    }

    [Fact]
    public async Task EditIncome_OwnWithoutMoneyRights_ThrowsAndKeepsIncome()
    {
        var master = CreateMasterWithoutMoney();
        var incomeId = await CreateIncomeAsMaster(master.UserId);

        await Should.ThrowAsync<NoAccessToProjectException>(() => CreateService(master.UserId).EditIncome(
            incomeId,
            EditIncomeRequest(new UserIdentification(master.UserId))));

        var income = expenses.ShouldHaveSingleItem();
        income.Name.ShouldBe("Спонсорский взнос");
        income.PlannedQuantity.ShouldBe(1);
    }

    [Fact]
    public async Task EditIncome_WithMoneyRights_EditsEverythingAndKeepsApproved()
    {
        var owner = CreateMasterWithoutMoney();
        var incomeId = await CreateIncomeAsMaster(owner.UserId);
        var newMaster = CreateMaster("Master3");

        await CreateService(mock.Master.UserId).EditIncome(
            incomeId,
            EditIncomeRequest(new UserIdentification(newMaster.UserId), categoryPath: "Гранты", actualQuantity: 2, actualPrice: 6500));

        var income = expenses.ShouldHaveSingleItem();
        income.MasterId.ShouldBe(newMaster.UserId);
        income.Name.ShouldBe("Спонсорский взнос (уточнено)");
        income.PlannedQuantity.ShouldBe(2);
        income.PlannedPrice.ShouldBe(7000);
        income.ActualQuantity.ShouldBe(2);
        income.ActualPrice.ShouldBe(6500);
        income.OccurredAt.ShouldBe(new DateTime(2026, 9, 1));
        var grants = categories.Single(c => c.Name == "Гранты");
        grants.Kind.ShouldBe(BudgetItemKind.Income);
        income.CategoryId.ShouldBe(grants.BudgetCategoryId);
        // Рост плана и факта выше плана у дохода одобрения не сбрасывает — правил сброса нет
        income.State.ShouldBe(BudgetItemState.Approved);
        income.Kind.ShouldBe(BudgetItemKind.Income);
    }

    [Fact]
    public async Task EditIncome_WithMasterIdOfNonMaster_Throws()
    {
        var incomeId = await CreateIncomeAsMaster(mock.Master.UserId);

        await Should.ThrowAsync<NoAccessToProjectException>(() => CreateService(mock.Master.UserId).EditIncome(
            incomeId,
            EditIncomeRequest(new UserIdentification(999))));

        expenses.ShouldHaveSingleItem().MasterId.ShouldBe(mock.Master.UserId);
    }

    [Fact]
    public async Task DeleteIncome_WithMoneyRights_RejectsAndWritesHistory()
    {
        var incomeId = await CreateIncomeAsMaster(mock.Master.UserId);

        await CreateService(mock.Master.UserId).DeleteIncome(incomeId);

        var income = expenses.ShouldHaveSingleItem();
        income.State.ShouldBe(BudgetItemState.Rejected);
        var approval = approvals.ShouldHaveSingleItem();
        approval.BudgetItemId.ShouldBe(income.BudgetItemId);
        approval.State.ShouldBe(BudgetItemState.Rejected);
        approval.ApprovedById.ShouldBe(mock.Master.UserId);
    }

    [Fact]
    public async Task DeleteIncome_Twice_DoesNotWriteSecondRecord()
    {
        var incomeId = await CreateIncomeAsMaster(mock.Master.UserId);
        var service = CreateService(mock.Master.UserId);
        await service.DeleteIncome(incomeId);

        await service.DeleteIncome(incomeId);

        expenses.ShouldHaveSingleItem().State.ShouldBe(BudgetItemState.Rejected);
        approvals.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task DeleteIncome_OwnWithoutMoneyRights_ThrowsAndKeepsIncome()
    {
        var master = CreateMasterWithoutMoney();
        var incomeId = await CreateIncomeAsMaster(master.UserId);

        await Should.ThrowAsync<NoAccessToProjectException>(() => CreateService(master.UserId).DeleteIncome(incomeId));

        expenses.ShouldHaveSingleItem().State.ShouldBe(BudgetItemState.Approved);
        approvals.ShouldBeEmpty();
    }

    [Fact]
    public async Task DeletedIncome_CannotBeEditedOrGetActual()
    {
        var incomeId = await CreateIncomeAsMaster(mock.Master.UserId);
        var service = CreateService(mock.Master.UserId);
        await service.DeleteIncome(incomeId);

        await Should.ThrowAsync<JoinValidationException>(() => service.EditIncome(
            incomeId,
            EditIncomeRequest(new UserIdentification(mock.Master.UserId))));
        await Should.ThrowAsync<JoinValidationException>(() => service.SetIncomeActual(incomeId, ActualIncome));

        var income = expenses.ShouldHaveSingleItem();
        income.State.ShouldBe(BudgetItemState.Rejected);
        income.Name.ShouldBe("Спонсорский взнос");
        income.ActualQuantity.ShouldBeNull();
    }

    [Fact]
    public async Task ExpenseOperations_OnIncome_ThrowNotFound()
    {
        var incomeId = await CreateIncomeAsMaster(mock.Master.UserId);
        var service = CreateService(mock.Master.UserId);

        await Should.ThrowAsync<JoinRpgEntityNotFoundException>(() => service.EditExpense(
            incomeId,
            EditRequest(new UserIdentification(mock.Master.UserId))));
        await Should.ThrowAsync<JoinRpgEntityNotFoundException>(() => service.SetExpenseActual(
            incomeId,
            new BudgetItemActual(1, 1, new DateOnly(2026, 8, 20))));
        await Should.ThrowAsync<JoinRpgEntityNotFoundException>(() => service.ApproveExpense(incomeId, null));
        await Should.ThrowAsync<JoinRpgEntityNotFoundException>(() => service.RejectExpense(incomeId, null));

        var income = expenses.ShouldHaveSingleItem();
        income.State.ShouldBe(BudgetItemState.Approved);
        income.Name.ShouldBe("Спонсорский взнос");
        approvals.ShouldBeEmpty();
    }

    [Fact]
    public async Task IncomeOperations_OnExpense_ThrowNotFound()
    {
        var expenseId = await CreateExpenseAsMaster();
        var service = CreateService(mock.Master.UserId);

        await Should.ThrowAsync<JoinRpgEntityNotFoundException>(() => service.EditIncome(
            expenseId,
            EditIncomeRequest(new UserIdentification(mock.Master.UserId))));
        await Should.ThrowAsync<JoinRpgEntityNotFoundException>(() => service.SetIncomeActual(expenseId, ActualIncome));
        await Should.ThrowAsync<JoinRpgEntityNotFoundException>(() => service.DeleteIncome(expenseId));

        var expense = expenses.ShouldHaveSingleItem();
        expense.State.ShouldBe(BudgetItemState.Proposed);
        expense.Name.ShouldBe("Аренда домика");
        expense.ActualQuantity.ShouldBeNull();
        approvals.ShouldBeEmpty();
    }

    [Fact]
    public async Task SamePathForExpenseAndIncome_CreatesSeparateCategoryTrees()
    {
        var service = CreateService(mock.Master.UserId);
        await service.CreateExpense(ProjectId, CreateRequest(new UserIdentification(mock.Master.UserId), categoryPath: "Мерч\\Футболки"));

        await service.CreateIncome(ProjectId, CreateIncomeRequest(new UserIdentification(mock.Master.UserId), categoryPath: "мерч\\Футболки"));

        categories.Count.ShouldBe(4);
        var expense = expenses.Single(e => e.Kind == BudgetItemKind.Expense);
        var income = expenses.Single(e => e.Kind == BudgetItemKind.Income);
        income.CategoryPathIds.ShouldNotContain(id => expense.CategoryPathIds.Contains(id));
        income.CategoryPathIds.ShouldAllBe(id => categories.Single(c => c.BudgetCategoryId == id).Kind == BudgetItemKind.Income);
        expense.CategoryPathIds.ShouldAllBe(id => categories.Single(c => c.BudgetCategoryId == id).Kind == BudgetItemKind.Expense);
    }

    [Fact]
    public async Task LoadCategoryPathSuggestions_ReturnsOnlyRequestedKind()
    {
        var service = CreateService(mock.Master.UserId);
        await CreateExpenseAsMaster();
        await service.CreateIncome(ProjectId, CreateIncomeRequest(new UserIdentification(mock.Master.UserId), categoryPath: "Гранты"));

        (await service.LoadCategoryPathSuggestions(ProjectId, BudgetItemKind.Expense))
            .ShouldBe(["Аренда базы", "Аренда базы\\Жилые корпуса"]);
        (await service.LoadCategoryPathSuggestions(ProjectId, BudgetItemKind.Income))
            .ShouldBe(["Гранты"]);
    }

    [Fact]
    public async Task LoadCategoryPathSuggestions_SkipsDeletedIncomes()
    {
        var service = CreateService(mock.Master.UserId);
        var incomeId = await service.CreateIncome(ProjectId, CreateIncomeRequest(new UserIdentification(mock.Master.UserId), categoryPath: "Гранты"));
        await service.DeleteIncome(incomeId);

        (await service.LoadCategoryPathSuggestions(ProjectId, BudgetItemKind.Income)).ShouldBeEmpty();
    }

    #endregion
}
