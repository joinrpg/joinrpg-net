using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Dal.Impl.Repositories;
using JoinRpg.DataModel;
using JoinRpg.DataModel.Extensions;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Finances;
using Shouldly;
using Xunit;

namespace JoinRpg.Dal.Impl.Test.Finances;

/// <summary>
/// Юнит-тесты чистого маппинга <see cref="BudgetItemMapper"/> (ADR030). БД не используется.
/// </summary>
public class BudgetItemMapperTest
{
    private static readonly ProjectIdentification ProjectId = new(1);

    private static readonly IReadOnlyDictionary<int, string> CategoryNames = new Dictionary<int, string>
    {
        [1] = "Аренда базы",
        [2] = "Жилые корпуса",
        [3] = "Антураж",
    };

    [Fact]
    public void PlannedExpenseMapsWithoutActual()
    {
        var expense = new BudgetItem
        {
            BudgetItemId = 10,
            ProjectId = ProjectId.Value,
            Name = "Корпус №1",
            Description = new MarkdownDbValue(),
            MasterId = 7,
            CreatedById = 7,
            PlannedQuantity = 2,
            PlannedPrice = 15000,
            State = BudgetItemState.Proposed,
            CategoryPathIds = [1, 2],
        };

        var info = BudgetItemMapper.Map(expense, CategoryNames);

        info.BudgetItemId.ShouldBe(expense.GetId());
        info.Name.ShouldBe("Корпус №1");
        info.PlannedCost.ShouldBe(30000);
        info.ActualCost.ShouldBeNull();
        info.State.ShouldBe(BudgetItemState.Proposed);
        info.MasterId.ShouldBe(new UserIdentification(7));
        info.CreatedById.ShouldBe(new UserIdentification(7));
        info.CategoryPath.Select(c => c.Name).ShouldBe(["Аренда базы", "Жилые корпуса"]);
        info.CategoryPath.Select(c => c.CategoryId)
            .ShouldBe([new BudgetCategoryIdentification(ProjectId, 1), new BudgetCategoryIdentification(ProjectId, 2)]);
    }

    [Fact]
    public void ActualMapsWithCost()
    {
        var expense = new BudgetItem
        {
            BudgetItemId = 11,
            ProjectId = ProjectId.Value,
            Name = "Макеты",
            MasterId = 8,
            CreatedById = 7,
            PlannedQuantity = 5,
            PlannedPrice = 2000,
            ActualQuantity = 4,
            ActualPrice = 1900,
            OccurredAt = new DateTime(2026, 10, 1),
            State = BudgetItemState.Approved,
            CategoryPathIds = [3],
        };

        var info = BudgetItemMapper.Map(expense, CategoryNames);

        info.ActualCost.ShouldBe(7600);
        info.OccurredAt.ShouldBe(new DateOnly(2026, 10, 1));
        info.CategoryPath.Single().Name.ShouldBe("Антураж");
    }

    [Fact]
    public void CategoryMapsWithParent()
    {
        var root = new BudgetCategory
        {
            BudgetCategoryId = 1,
            ProjectId = ProjectId.Value,
            Name = "Аренда базы",
            ParentCategoryId = null,
            ParentCategoryIds = [],
        };
        var leaf = new BudgetCategory
        {
            BudgetCategoryId = 2,
            ProjectId = ProjectId.Value,
            Name = "Жилые корпуса",
            ParentCategoryId = 1,
            ParentCategoryIds = [1],
        };
        var names = new Dictionary<int, string> { [1] = "Аренда базы", [2] = "Жилые корпуса" };

        BudgetItemMapper.MapCategory(root, hasActiveDirectExpenses: false, names).ParentCategoryId.ShouldBeNull();
        var mappedLeaf = BudgetItemMapper.MapCategory(leaf, hasActiveDirectExpenses: true, names);
        mappedLeaf.ParentCategoryId.ShouldBe(new BudgetCategoryIdentification(ProjectId, 1));
        mappedLeaf.IsActive.ShouldBeTrue();
        mappedLeaf.HasActiveDirectExpenses.ShouldBeTrue();
        mappedLeaf.FullPath.ShouldBe("Аренда базы\\Жилые корпуса");
        mappedLeaf.Kind.ShouldBe(BudgetItemKind.Expense);
    }

    [Fact]
    public void IncomeMapsWithKind()
    {
        var income = new BudgetItem
        {
            BudgetItemId = 12,
            ProjectId = ProjectId.Value,
            Name = "Спонсорский взнос",
            MasterId = 7,
            CreatedById = 7,
            PlannedQuantity = 1,
            PlannedPrice = 10000,
            State = BudgetItemState.Approved,
            Kind = BudgetItemKind.Income,
            CategoryPathIds = [3],
        };
        var category = new BudgetCategory
        {
            BudgetCategoryId = 3,
            ProjectId = ProjectId.Value,
            Name = "Антураж",
            ParentCategoryIds = [],
            Kind = BudgetItemKind.Income,
        };

        BudgetItemMapper.Map(income, CategoryNames).Kind.ShouldBe(BudgetItemKind.Income);
        BudgetItemMapper.MapCategory(category, hasActiveDirectExpenses: true, CategoryNames).Kind.ShouldBe(BudgetItemKind.Income);
    }
}
