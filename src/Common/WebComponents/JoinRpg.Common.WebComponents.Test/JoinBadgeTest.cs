using System.ComponentModel.DataAnnotations;

namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// Контракт <see cref="JoinBadge"/>: флаг <see cref="JoinBadge.For"/> и подпись из
/// <see cref="JoinBadge.ForExpression"/>, пара <see cref="JoinBadge.Label"/> /
/// <see cref="JoinBadge.ChildContent"/>, прочие атрибуты.
/// </summary>
public class JoinBadgeTest
{
    [Fact]
    public void ForFalse_RendersNothing()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<JoinBadge>(p => p
            .Add(x => x.For, false)
            .Add(x => x.Label, "бейдж"));

        cut.Markup.Trim().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(null)]
    public void ForTrueOrNotSet_RendersBadge(bool? @for)
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<JoinBadge>(p => p
            .Add(x => x.For, @for)
            .Add(x => x.Label, "бейдж"));

        cut.Find(".join-badge").TextContent.ShouldBe("бейдж");
    }

    [Fact]
    public void ForExpression_LabelIsDisplayName()
    {
        using var ctx = new BunitContext();
        var model = new Options { Comments = true };

        var cut = ctx.Render<JoinBadge>(p => p
            .Add(x => x.For, model.Comments)
            .Add(x => x.ForExpression, () => model.Comments));

        cut.Find(".join-badge").TextContent.ShouldBe("Комментарии");
    }

    [Fact]
    public void ForExpressionAndLabel_LabelWins()
    {
        using var ctx = new BunitContext();
        var model = new Options { Comments = true };

        var cut = ctx.Render<JoinBadge>(p => p
            .Add(x => x.For, model.Comments)
            .Add(x => x.ForExpression, () => model.Comments)
            .Add(x => x.Label, "своя подпись"));

        cut.Find(".join-badge").TextContent.ShouldBe("своя подпись");
    }

    [Fact]
    public void LabelAndChildContent_ChildContentWins()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<JoinBadge>(p => p
            .Add(x => x.Label, "строка")
            .AddChildContent("<b>разметка</b>"));

        cut.Find(".join-badge").InnerHtml.ShouldBe("<b>разметка</b>");
    }

    [Fact]
    public void AdditionalAttributes_ReachSpan_AndClassIsAppended()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<JoinBadge>(p => p
            .Add(x => x.Label, "бейдж")
            .Add(x => x.Variation, VariationStyleEnum.Danger)
            .AddUnmatched("class", "extra")
            .AddUnmatched("data-test", "badge"));

        var badge = cut.Find("span.join-badge");
        badge.ClassList.ShouldBe(["join-badge", "join-badge--danger", "extra"], ignoreOrder: true);
        badge.GetAttribute("data-test").ShouldBe("badge");
    }

    private class Options
    {
        [Display(Name = "Комментарии")]
        public bool Comments { get; set; }
    }
}
