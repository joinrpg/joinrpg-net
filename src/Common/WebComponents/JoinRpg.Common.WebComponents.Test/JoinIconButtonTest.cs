namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// <see cref="JoinIconButton"/> — ссылка из одной иконки: иконка и подсказка из пресета или явные,
/// подсказка — ещё и имя ссылки для экранного диктора, поэтому без неё компонент не рендерится.
/// </summary>
public class JoinIconButtonTest
{
    private static BunitContext CreateContext()
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        return ctx;
    }

    [Fact]
    public void Preset_GivesIconAndTitle()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinIconButton>(p => p
            .Add(x => x.Preset, ButtonPreset.Edit)
            .Add(x => x.Href, "/x"));

        cut.Find(".join-tooltip__popup").TextContent.ShouldBe("Изменить");
        cut.Find("a").GetAttribute("aria-label").ShouldBe("Изменить");
        cut.Markup.ShouldContain(JoinIconDefinitions.Get(JoinIconType.Edit).IconName);
    }

    [Fact]
    public void ExplicitIconAndTitle_OverridePreset()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinIconButton>(p => p
            .Add(x => x.Preset, ButtonPreset.Edit)
            .Add(x => x.Icon, JoinIconType.Claim)
            .Add(x => x.Title, "Редактировать персонажа")
            .Add(x => x.Href, "/x"));

        cut.Find(".join-tooltip__popup").TextContent.ShouldBe("Редактировать персонажа");
        cut.Find("a").GetAttribute("aria-label").ShouldBe("Редактировать персонажа");
        cut.Markup.ShouldContain(JoinIconDefinitions.Get(JoinIconType.Claim).IconName);
        cut.Markup.ShouldNotContain(JoinIconDefinitions.Get(JoinIconType.Edit).IconName);
    }

    [Fact]
    public void WithoutTitleAndPresetLabel_Throws()
    {
        using var ctx = CreateContext();
        Should.Throw<InvalidOperationException>(() => ctx.Render<JoinIconButton>(p => p
            .Add(x => x.Icon, JoinIconType.Help)
            .Add(x => x.Href, "/x")));
    }

    [Fact]
    public void Href_AndAdditionalAttributes_GoToLink_ClassAppended()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinIconButton>(p => p
            .Add(x => x.Icon, JoinIconType.Help)
            .Add(x => x.Title, "Справка")
            .Add(x => x.Href, "https://docs.joinrpg.ru")
            .AddUnmatched("class", "extra")
            .AddUnmatched("target", "_blank")
            .AddUnmatched("rel", "noopener"));

        var link = cut.Find("a");
        link.GetAttribute("href").ShouldBe("https://docs.joinrpg.ru");
        link.GetAttribute("target").ShouldBe("_blank");
        link.GetAttribute("rel").ShouldBe("noopener");
        link.ClassList.ShouldContain("join-icon-button");
        link.ClassList.ShouldContain("extra");
    }
}
