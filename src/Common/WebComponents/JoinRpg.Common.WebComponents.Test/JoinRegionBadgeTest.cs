using JoinRpg.Common.PrimitiveTypes;

namespace JoinRpg.Common.WebComponents.Test;

public class JoinRegionBadgeTest
{
    [Fact]
    public void RendersShortName_WithFullNameInTooltip()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<JoinRegionBadge>(p => p.Add(x => x.Region, Region.SanktPeterburg));

        cut.Find(".join-badge").TextContent.Trim().ShouldBe("СПб");
        cut.Find(".join-tooltip__popup").TextContent.Trim().ShouldBe("Санкт-Петербург");
    }

    [Fact]
    public void DefaultVariation_IsInfo()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<JoinRegionBadge>(p => p.Add(x => x.Region, Region.Moskva));

        cut.Find(".join-badge").ClassList.ShouldContain("join-badge--info");
    }

    [Fact]
    public void ExplicitNullVariation_IsRegionDefault()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<JoinRegionBadge>(p => p
            .Add(x => x.Region, Region.Moskva)
            .Add(x => x.Variation, null));

        cut.Find(".join-badge").ClassList.ShouldContain("join-badge--info");
    }

    [Fact]
    public void AdditionalAttributes_ReachBadge()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<JoinRegionBadge>(p => p
            .Add(x => x.Region, Region.Moskva)
            .AddUnmatched("id", "region-badge")
            .AddUnmatched("data-region", "msk"));

        var badge = cut.Find(".join-badge");
        badge.Id.ShouldBe("region-badge");
        badge.GetAttribute("data-region").ShouldBe("msk");
    }
}
