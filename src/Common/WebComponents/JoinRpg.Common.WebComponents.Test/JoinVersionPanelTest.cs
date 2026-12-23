namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// Контракт <see cref="JoinVersionPanel"/>: строка коммита — только когда известны и хеш, и адрес;
/// ссылка на коммит открывается в новой вкладке без доступа к <c>window.opener</c>.
/// </summary>
public class JoinVersionPanelTest
{
    [Fact]
    public void WithCommit_ShowsLinkInNewTabWithNoopener()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinVersionPanel>(p => p
            .Add(x => x.Version, "1.2.3")
            .Add(x => x.CommitSha, "abc123")
            .Add(x => x.CommitUrl, new Uri("https://github.com/joinrpg/joinrpg-net/commit/abc123")));

        cut.Find("div.join-panel__body").TextContent.ShouldContain("1.2.3");
        var link = cut.Find("a");
        link.TextContent.ShouldBe("abc123");
        link.GetAttribute("href").ShouldBe("https://github.com/joinrpg/joinrpg-net/commit/abc123");
        link.GetAttribute("target").ShouldBe("_blank");
        link.GetAttribute("rel").ShouldBe("noopener");
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("abc123", null)]
    [InlineData(null, "https://github.com/joinrpg/joinrpg-net/commit/abc123")]
    public void WithoutCommitShaOrUrl_NoCommitLine(string? commitSha, string? commitUrl)
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinVersionPanel>(p => p
            .Add(x => x.Version, "1.2.3")
            .Add(x => x.CommitSha, commitSha)
            .Add(x => x.CommitUrl, commitUrl is null ? null : new Uri(commitUrl)));

        var text = cut.Find("div.join-panel__body").TextContent;
        text.ShouldContain("1.2.3");
        text.ShouldNotContain("Коммит");
        cut.FindAll("a").ShouldBeEmpty();
    }

    [Fact]
    public void AdditionalAttributes_GoToPanelRoot_ClassIsAppended()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinVersionPanel>(p => p
            .Add(x => x.Version, "1.2.3")
            .AddUnmatched("id", "version")
            .AddUnmatched("class", "extra"));

        var root = cut.Find("div.join-panel");
        root.Id.ShouldBe("version");
        root.ClassList.ShouldContain("join-panel");
        root.ClassList.ShouldContain("extra");
    }
}
