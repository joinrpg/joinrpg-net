namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// <see cref="JoinBadge.TitleContent"/> — подсказка бейджа разметкой, когда простой строки
/// <see cref="JoinBadge.Title"/> мало (статус оплаты заявки в гриде заявок).
/// </summary>
public class JoinBadgeTitleContentTest
{
    [Fact]
    public void TitleContent_IsRenderedInsideTooltip()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<JoinBadge>(p => p
            .Add(x => x.ChildContent, "<b>500 / 1000</b>")
            .Add(x => x.TitleContent, "<span>(переплата 400)</span>"));

        cut.Find(".join-tooltip__popup").InnerHtml.ShouldBe("<span>(переплата 400)</span>");
    }

    [Fact]
    public void WithoutTitleAndTitleContent_NoTooltipWrapper()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<JoinBadge>(p => p.Add(x => x.Label, "бейдж"));

        cut.FindAll(".join-tooltip").ShouldBeEmpty();
    }
}
