using Microsoft.AspNetCore.Components;

namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// Меню JoinDotsMenu открывается браузером (нативный <c>&lt;details&gt;</c>), поэтому JS Bootstrap
/// ему не нужен — как и JoinDropdownButton (#5975).
/// </summary>
public class JoinDotsMenuTest
{
    private static readonly RenderFragment OneItem = b =>
    {
        b.OpenComponent<JoinMenuItem>(0);
        b.AddAttribute(1, nameof(JoinMenuItem.Href), "/go");
        b.AddAttribute(2, nameof(JoinMenuItem.Label), "пункт");
        b.CloseComponent();
    };

    [Fact]
    public void RendersNativeDetailsMenu_WithIconToggle()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinDotsMenu>(p => p.Add(x => x.ChildContent, OneItem));

        var summary = cut.Find("details.join-dropdown-button > summary");
        summary.GetAttribute("aria-label").ShouldBe("Действия");
        summary.QuerySelector("svg").ShouldNotBeNull(); // иконка «три точки»
        cut.Find("details.join-dropdown-button > ul > li > a").GetAttribute("href").ShouldBe("/go");
    }

    [Fact]
    public void Title_OverridesDefaultName()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinDotsMenu>(p => p
            .Add(x => x.Title, "Действия с группой")
            .Add(x => x.ChildContent, OneItem));

        cut.Find("summary").GetAttribute("aria-label").ShouldBe("Действия с группой");
    }

    /// <summary>Вне группы «три точки» маленькие — как было всегда.</summary>
    [Fact]
    public void WithoutSizeOutsideGroup_IsSmall()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinDotsMenu>(p => p.Add(x => x.ChildContent, OneItem));

        cut.Find("summary").ClassList.ShouldContain("join-button--sm");
    }

    /// <summary>Без своего Size внутри группы берётся размер группы, а не маленький по умолчанию.</summary>
    [Fact]
    public void WithoutSizeInsideGroup_TakesGroupSize()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinButtonGroup>(p => p
            .Add(x => x.Size, SizeStyleEnum.Large)
            .AddChildContent<JoinDotsMenu>(m => m.Add(x => x.ChildContent, OneItem)));

        var classes = cut.Find("summary").ClassList;
        classes.ShouldContain("join-button--lg");
        classes.ShouldNotContain("join-button--sm");
    }

    [Fact]
    public void OwnSize_WinsOverGroupSize()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinButtonGroup>(p => p
            .Add(x => x.Size, SizeStyleEnum.Large)
            .AddChildContent<JoinDotsMenu>(m => m
                .Add(x => x.Size, SizeStyleEnum.ExtraSmall)
                .Add(x => x.ChildContent, OneItem)));

        cut.Find("summary").ClassList.ShouldContain("join-button--xs");
    }

    [Fact]
    public void AlignRight_PinsMenuToRightEdge()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinDotsMenu>(p => p
            .Add(x => x.AlignRight, true)
            .Add(x => x.ChildContent, OneItem));

        cut.Find("ul").ClassList.ShouldContain("join-dropdown-button__menu--right");
    }

    [Fact]
    public void Disabled_And_AdditionalAttributes_ReachDropdownButton()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinDotsMenu>(p => p
            .Add(x => x.Disabled, true)
            .Add(x => x.Variation, VariationStyleEnum.Danger)
            .Add(x => x.ChildContent, OneItem)
            .AddUnmatched("data-test", "dots"));

        cut.Find("details").GetAttribute("data-test").ShouldBe("dots");
        var summary = cut.Find("summary");
        summary.GetAttribute("aria-disabled").ShouldBe("true");
        summary.ClassList.ShouldContain("join-button--danger");
    }
}
