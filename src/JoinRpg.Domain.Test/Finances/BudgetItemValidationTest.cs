using System.ComponentModel.DataAnnotations;
using JoinRpg.DataModel;

namespace JoinRpg.Domain.Test.Finances;

public class BudgetItemValidationTest
{
    private static BudgetItem ValidPlannedExpense() => new()
    {
        Name = "Аренда базы",
        PlannedQuantity = 2,
        PlannedPrice = 15000,
    };

    private static string[] Validate(BudgetItem expense)
        => [.. expense.Validate(new ValidationContext(expense))
            .SelectMany(r => r.MemberNames)];

    [Fact]
    public void ValidPlannedExpensePasses() => Validate(ValidPlannedExpense()).ShouldBeEmpty();

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void EmptyNameFails(string name)
    {
        var expense = ValidPlannedExpense();
        expense.Name = name;
        Validate(expense).ShouldContain(nameof(BudgetItem.Name));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void NonPositivePlannedQuantityFails(int quantity)
    {
        var expense = ValidPlannedExpense();
        expense.PlannedQuantity = quantity;
        Validate(expense).ShouldContain(nameof(BudgetItem.PlannedQuantity));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void NonPositivePlannedPriceFails(int price)
    {
        var expense = ValidPlannedExpense();
        expense.PlannedPrice = price;
        Validate(expense).ShouldContain(nameof(BudgetItem.PlannedPrice));
    }

    [Fact]
    public void ActualPriceWithoutQuantityFails()
    {
        var expense = ValidPlannedExpense();
        expense.ActualPrice = 1000;
        Validate(expense).ShouldContain(nameof(BudgetItem.ActualPrice));
    }

    [Fact]
    public void ActualQuantityWithoutPriceFails()
    {
        var expense = ValidPlannedExpense();
        expense.ActualQuantity = 1;
        Validate(expense).ShouldContain(nameof(BudgetItem.ActualQuantity));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void NonPositiveActualQuantityFails(int quantity)
    {
        var expense = ValidPlannedExpense();
        expense.ActualQuantity = quantity;
        expense.ActualPrice = 1000;
        Validate(expense).ShouldContain(nameof(BudgetItem.ActualQuantity));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void NonPositiveActualPriceFails(int price)
    {
        var expense = ValidPlannedExpense();
        expense.ActualQuantity = 1;
        expense.ActualPrice = price;
        Validate(expense).ShouldContain(nameof(BudgetItem.ActualPrice));
    }

    [Fact]
    public void ValidActualPasses()
    {
        var expense = ValidPlannedExpense();
        expense.ActualQuantity = 2;
        expense.ActualPrice = 14000;
        expense.OccurredAt = new DateTime(2026, 10, 1);
        Validate(expense).ShouldBeEmpty();
    }

    [Fact]
    public void ActualWithoutSpentAtPasses()
    {
        var expense = ValidPlannedExpense();
        expense.ActualQuantity = 2;
        expense.ActualPrice = 14000;
        Validate(expense).ShouldBeEmpty();
    }

    [Fact]
    public void PlannedPriceWithKopecksPasses()
    {
        var expense = ValidPlannedExpense();
        expense.PlannedPrice = 49.90m;
        Validate(expense).ShouldBeEmpty();
    }

    [Fact]
    public void PlannedPriceWithSubKopeckFractionFails()
    {
        // Больше двух знаков: SQL Server молча округлит decimal(18,2) — цена станет 0,00
        var expense = ValidPlannedExpense();
        expense.PlannedPrice = 0.001m;
        Validate(expense).ShouldContain(nameof(BudgetItem.PlannedPrice));
    }

    [Fact]
    public void PlannedPriceBeyondDecimal182Fails()
    {
        // Не влезает в decimal(18,2): умерло бы arithmetic overflow в БД вместо валидации
        var expense = ValidPlannedExpense();
        expense.PlannedPrice = 10000000000000000m;
        Validate(expense).ShouldContain(nameof(BudgetItem.PlannedPrice));
    }

    [Fact]
    public void ActualPriceWithKopecksPasses()
    {
        var expense = ValidPlannedExpense();
        expense.ActualQuantity = 2;
        expense.ActualPrice = 14000.50m;
        Validate(expense).ShouldBeEmpty();
    }

    [Fact]
    public void ActualPriceWithSubKopeckFractionFails()
    {
        var expense = ValidPlannedExpense();
        expense.ActualQuantity = 2;
        expense.ActualPrice = 0.001m;
        Validate(expense).ShouldContain(nameof(BudgetItem.ActualPrice));
    }

    [Fact]
    public void SpentAtWithoutActualPasses()
    {
        // Дата — единое опциональное поле: может быть указана и у планового расхода (без факта)
        var expense = ValidPlannedExpense();
        expense.OccurredAt = new DateTime(2026, 10, 1);
        Validate(expense).ShouldBeEmpty();
    }
}
