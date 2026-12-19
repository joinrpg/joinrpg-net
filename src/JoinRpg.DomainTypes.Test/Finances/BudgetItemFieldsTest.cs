using JoinRpg.DomainTypes.Finances;

namespace JoinRpg.DomainTypes.Test.Finances;

public class BudgetItemFieldsTest
{
    private static BudgetItemFields Fields(int? actualQuantity, decimal? actualPrice)
        => new(new UserIdentification(1), "Аренда", "Аренда базы", 2, 5000, null, null, actualQuantity, actualPrice);

    [Theory]
    [InlineData(1, null)]
    [InlineData(null, 100)]
    public void ValidateActualPair_OnlyOneHalf_Throws(int? actualQuantity, int? actualPrice)
        => _ = Should.Throw<JoinValidationException>(() => Fields(actualQuantity, actualPrice).ValidateActualPair());

    [Theory]
    [InlineData(null, null)]
    [InlineData(3, 100)]
    public void ValidateActualPair_BothOrNeither_Passes(int? actualQuantity, int? actualPrice)
        => Should.NotThrow(() => Fields(actualQuantity, actualPrice).ValidateActualPair());

    [Fact]
    public void Costs_AreQuantityTimesPrice()
    {
        var fields = Fields(3, 100.10m);

        fields.PlannedCost.ShouldBe(10000);
        fields.ActualCost.ShouldBe(300.30m);
    }

    [Fact]
    public void ActualCost_WithoutActual_IsNull() => Fields(null, null).ActualCost.ShouldBeNull();

    [Fact]
    public void BudgetItemActual_Cost_IsQuantityTimesPrice()
        => new BudgetItemActual(3, 100.10m, new DateOnly(2026, 8, 20)).Cost.ShouldBe(300.30m);
}
