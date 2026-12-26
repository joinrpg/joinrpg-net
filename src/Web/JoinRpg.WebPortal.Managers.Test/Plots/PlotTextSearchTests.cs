using JoinRpg.WebPortal.Managers.Plots;

namespace JoinRpg.WebPortal.Managers.Test.Plots;

public class PlotTextSearchTests
{
    [Fact]
    public void Fragment_IsAroundMatch_AndKeepsWholeWords()
    {
        var text = string.Join(' ', Enumerable.Repeat("слово", 100)) + " %персонаж123 заговор %персонаж456 " + string.Join(' ', Enumerable.Repeat("слово", 100));

        var fragment = PlotTextSearch.GetFragment(text, PlotTextSearch.FindFirst(text, ["заговор"]).ShouldNotBeNull());

        fragment.ShouldContain("%персонаж123 заговор %персонаж456");
        fragment.ShouldStartWith("…слово ");
        fragment.ShouldEndWith(" слово…");
        fragment.Length.ShouldBeLessThan(PlotTextSearch.FragmentLength + 20);
    }

    /// <summary>В тексте без пробелов целое слово — это весь текст.</summary>
    [Fact]
    public void Fragment_OfTextWithoutSpaces_IsStillLimited()
        => PlotTextSearch.GetFragment(new string('а', 10_000), (5_000, 3)).Length.ShouldBeLessThan(250);

    [Fact]
    public void Fragment_OfShortText_IsWholeText()
        => PlotTextSearch.GetFragment("Короткий текст", (0, 8)).ShouldBe("Короткий текст");

    [Fact]
    public void FindFirst_IgnoresCaseAndYo_AndTakesEarliest()
    {
        PlotTextSearch.FindFirst("Жил Чёрный граф", ["граф", "черный"]).ShouldBe((4, 6));
        PlotTextSearch.FindFirst("Жил граф", ["барон"]).ShouldBeNull();
    }

    [Theory]
    [InlineData("%персонаж123 и %персонаж12", 15)]
    [InlineData("%персонаж12(граф)", 0)]
    [InlineData("(%персонаж12) %персонаж12", 14)]
    [InlineData("%контакты12 %персонаж12", 0)]
    public void FindDirective_TakesEarliestThatIsRendered(string text, int start)
        => PlotTextSearch.FindDirective(text, ["%персонаж", "%контакты"], 12).ShouldBe((start, 11));
}
