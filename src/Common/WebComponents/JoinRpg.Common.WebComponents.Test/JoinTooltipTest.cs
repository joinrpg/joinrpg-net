namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// Контракт <see cref="JoinTooltip"/>: обёртка появляется только при заданной подсказке, разметка подсказки
/// побеждает строку, цель связана с подсказкой через <c>aria-describedby</c> (стандарт 22), а размещение
/// и блочный режим доходят до скрипта и CSS. Показ по наведению и фокусу — в JS, bUnit его не исполняет.
/// </summary>
public class JoinTooltipTest
{
    [Fact]
    public void WithoutTitle_RendersOnlyChildContent()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinTooltip>(p => p
            .Add(x => x.AdditionalAttributes, new Dictionary<string, object> { ["class"] = "extra" })
            .AddChildContent("<b>цель</b>"));

        cut.MarkupMatches("<b>цель</b>");
    }

    [Fact]
    public void TitleContentWinsOverTitle()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinTooltip>(p => p
            .Add(x => x.Title, "строка")
            .Add(x => x.TitleContent, "<i>разметка</i>")
            .AddChildContent("цель"));

        cut.Find(".join-tooltip__popup").InnerHtml.Trim().ShouldBe("<i>разметка</i>");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TargetIsDescribedByPopup(bool block)
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinTooltip>(p => p
            .Add(x => x.Title, "Подсказка")
            .Add(x => x.Block, block)
            .AddChildContent("цель"));

        var popup = cut.Find(".join-tooltip__popup");
        popup.GetAttribute("role").ShouldBe("tooltip");
        popup.Id.ShouldNotBeNullOrEmpty();
        cut.Find(".join-tooltip__target").GetAttribute("aria-describedby").ShouldBe(popup.Id);
    }

    [Fact]
    public void EachTooltipHasOwnPopupId()
    {
        using var ctx = new BunitContext();
        var first = ctx.Render<JoinTooltip>(p => p.Add(x => x.Title, "Первая"));
        var second = ctx.Render<JoinTooltip>(p => p.Add(x => x.Title, "Вторая"));

        first.Find(".join-tooltip__popup").Id.ShouldNotBe(second.Find(".join-tooltip__popup").Id);
    }

    [Theory]
    [InlineData(TooltipPlacement.Bottom, "bottom")]
    [InlineData(TooltipPlacement.Top, "top")]
    [InlineData(TooltipPlacement.Left, "left")]
    [InlineData(TooltipPlacement.Right, "right")]
    public void PlacementGoesToScript(TooltipPlacement placement, string expected)
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinTooltip>(p => p
            .Add(x => x.Title, "Подсказка")
            .Add(x => x.Placement, placement));

        cut.Find(".join-tooltip").GetAttribute("data-join-tooltip-placement").ShouldBe(expected);
    }

    [Theory]
    [InlineData(false, "span", "join-tooltip")]
    [InlineData(true, "div", "join-tooltip join-tooltip--block")]
    public void BlockIsBlockModifier(bool block, string tag, string expectedClass)
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinTooltip>(p => p
            .Add(x => x.Title, "Подсказка")
            .Add(x => x.Block, block));

        var root = cut.Find(".join-tooltip");
        root.TagName.ShouldBe(tag.ToUpperInvariant());
        root.GetAttribute("class").ShouldBe(expectedClass);
    }

    [Fact]
    public void AdditionalAttributesGoToRoot_ClassIsAppended()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinTooltip>(p => p
            .Add(x => x.Title, "Подсказка")
            .Add(x => x.AdditionalAttributes, new Dictionary<string, object>
            {
                ["class"] = "extra",
                ["data-test"] = "1",
            }));

        var root = cut.Find(".join-tooltip");
        root.GetAttribute("class").ShouldBe("join-tooltip extra");
        root.GetAttribute("data-test").ShouldBe("1");
    }

#pragma warning disable CS0618 // Проверяем само устаревшее имя
    [Fact]
    public void ObsoleteTooltip_RendersAsJoinTooltip()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<Tooltip>(p => p.Add(x => x.Title, "Подсказка"));

        cut.Find(".join-tooltip__popup").TextContent.Trim().ShouldBe("Подсказка");
    }
#pragma warning restore CS0618
}
