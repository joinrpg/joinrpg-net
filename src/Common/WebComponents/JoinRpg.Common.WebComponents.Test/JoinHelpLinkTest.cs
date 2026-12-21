namespace JoinRpg.Common.WebComponents.Test;

public class JoinHelpLinkTest
{
    [Fact]
    public void Link_IsPathInsideDocs()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinHelpLink>(p => p.Add(x => x.Link, "recovery-2026.html#for-players"));

        cut.Find("a").GetAttribute("href").ShouldBe("https://docs.joinrpg.ru/recovery-2026.html#for-players");
    }

    [Fact]
    public void WithLabel_RendersTextWithoutAriaLabel()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinHelpLink>(p => p
            .Add(x => x.Link, "")
            .Add(x => x.Label, "Подробнее"));

        cut.Find(".join-help-link__text").TextContent.ShouldBe("Подробнее");
        cut.Find("a").HasAttribute("aria-label").ShouldBeFalse();
    }

    [Fact]
    public void WithLabelAndTitle_TitleIsOnlyTooltip()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinHelpLink>(p => p
            .Add(x => x.Link, "")
            .Add(x => x.Label, "Подробнее")
            .Add(x => x.Title, "Инструкция"));

        cut.Find("a").HasAttribute("aria-label").ShouldBeFalse();
        cut.Find("[role=tooltip]").TextContent.ShouldContain("Инструкция");
    }

    [Fact]
    public void IconOnly_HasDefaultAccessibleName()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinHelpLink>(p => p.Add(x => x.Link, ""));

        cut.FindAll(".join-help-link__text").ShouldBeEmpty();
        cut.Find("a").GetAttribute("aria-label").ShouldBe("Справка");
    }

    [Fact]
    public void IconOnly_TitleBecomesAccessibleName()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinHelpLink>(p => p
            .Add(x => x.Link, "")
            .Add(x => x.Title, "Как настроить поля заявки"));

        cut.Find("a").GetAttribute("aria-label").ShouldBe("Как настроить поля заявки");
    }

    [Fact]
    public void AdditionalAttributes_ReachLink_ClassIsAppended()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinHelpLink>(p => p
            .Add(x => x.Link, "")
            .AddUnmatched("class", "extra")
            .AddUnmatched("data-test", "1")
            .AddUnmatched("aria-label", "Своё имя"));

        var link = cut.Find("a");
        link.ClassList.ShouldContain("join-help-link");
        link.ClassList.ShouldContain("extra");
        link.GetAttribute("data-test").ShouldBe("1");
        link.GetAttribute("aria-label").ShouldBe("Своё имя");
    }
}
