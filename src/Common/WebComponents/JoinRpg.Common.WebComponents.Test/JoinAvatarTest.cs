namespace JoinRpg.Common.WebComponents.Test;

public class JoinAvatarTest
{
    private static readonly Uri AvatarUri = new("https://example.com/avatar.png");

    [Fact]
    public void SizePxSetsWidthAndHeight()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinAvatar>(p => p
            .Add(x => x.Uri, AvatarUri)
            .Add(x => x.SizePx, 48));

        var img = cut.Find("img.join-avatar");
        img.GetAttribute("width").ShouldBe("48");
        img.GetAttribute("height").ShouldBe("48");
        img.GetAttribute("src").ShouldBe("https://example.com/avatar.png");
        img.HasAttribute("style").ShouldBeFalse();
    }

    [Fact]
    public void AltIsEmptyByDefault()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinAvatar>(p => p
            .Add(x => x.Uri, AvatarUri)
            .Add(x => x.SizePx, 32));

        var img = cut.Find("img");
        img.HasAttribute("alt").ShouldBeTrue();
        img.GetAttribute("alt").ShouldBe("");
    }

    [Fact]
    public void AltFromParameter()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinAvatar>(p => p
            .Add(x => x.Uri, AvatarUri)
            .Add(x => x.SizePx, 32)
            .Add(x => x.Alt, "Аватар"));

        cut.Find("img").GetAttribute("alt").ShouldBe("Аватар");
    }

    [Fact]
    public void AdditionalAttributesReachImgAndClassIsAppended()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinAvatar>(p => p
            .Add(x => x.Uri, AvatarUri)
            .Add(x => x.SizePx, 32)
            .AddUnmatched("loading", "lazy")
            .AddUnmatched("class", "extra"));

        var img = cut.Find("img");
        img.GetAttribute("loading").ShouldBe("lazy");
        img.ClassList.ShouldBe(["join-avatar", "extra"], ignoreOrder: true);
    }

    [Fact]
    public void RelativeUriIsRenderedAsIs()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinAvatar>(p => p
            .Add(x => x.Uri, new Uri("/avatars/1.png", UriKind.Relative))
            .Add(x => x.SizePx, 32));

        cut.Find("img").GetAttribute("src").ShouldBe("/avatars/1.png");
    }
}
