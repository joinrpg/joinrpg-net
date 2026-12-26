namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// Сворачивает и раскрывает текст браузер, а мерит скрипт пакета, поэтому тест проверяет то, на что они опираются.
/// </summary>
public class JoinCollapsibleTextTest
{
    /// <summary>Закрытый &lt;details&gt; прячет своё содержимое целиком — первые строки должны лежать снаружи.</summary>
    [Fact]
    public void Text_IsOutsideOfDetails()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinCollapsibleText>(p => p.AddChildContent("<p>текст</p>"));

        cut.Find("join-collapsible-text > .join-collapsible-text__body p").TextContent.ShouldBe("текст");
        cut.FindAll("details p").ShouldBeEmpty();
        cut.Find("join-collapsible-text > details > summary").GetAttribute("aria-controls")
            .ShouldBe(cut.Find(".join-collapsible-text__body").Id);
    }

    [Fact]
    public void LinesAndLabels_AreConfigurable()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinCollapsibleText>(p => p
            .AddChildContent("текст")
            .Add(x => x.Lines, 5)
            .Add(x => x.MoreLabel, "Ещё")
            .Add(x => x.LessLabel, "Меньше"));

        cut.Find(".join-collapsible-text__body").GetAttribute("style").ShouldBe("--join-collapsible-text-lines: 5");
        cut.Find("summary .join-collapsible-text__more").TextContent.ShouldBe("Ещё");
        cut.Find("summary .join-collapsible-text__less").TextContent.ShouldBe("Меньше");
    }
}
