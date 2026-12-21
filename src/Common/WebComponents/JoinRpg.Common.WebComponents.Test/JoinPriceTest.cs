namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// Цена — decimal: копейки показываются только если они есть («1500», «49,9»),
/// целые рубли без дробной части. Разделитель — запятая (русская локаль).
/// Знак рубля — текст в разметке, а не CSS-псевдоэлемент: копируется вместе с суммой.
/// </summary>
public class JoinPriceTest
{
    [Theory]
    [InlineData(0, "0 ₽")]
    [InlineData(1500, "1500 ₽")]
    [InlineData(-200, "-200 ₽")]
    [InlineData(49.90, "49,9 ₽")]
    [InlineData(0.05, "0,05 ₽")]
    public void RendersKopecksOnlyWhenPresentWithRubleSign(decimal price, string expected)
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinPrice>(p => p.Add(x => x.Price, price));

        cut.Find(".join-price").TextContent.ShouldBe(expected);
    }

    [Fact]
    public void RubleSignIsMarkedAsCurrencyElement()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinPrice>(p => p.Add(x => x.Price, 1500m));

        cut.Find(".join-price > .join-price__currency").TextContent.ShouldBe("₽");
    }

    [Fact]
    public void AdditionalAttributesReachRootAndClassIsAppended()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinPrice>(p => p
            .Add(x => x.Price, 1500m)
            .AddUnmatched("id", "fee_disp")
            .AddUnmatched("class", "extra"));

        var root = cut.Find("#fee_disp");
        root.ClassList.ShouldContain("join-price");
        root.ClassList.ShouldContain("extra");
    }
}
