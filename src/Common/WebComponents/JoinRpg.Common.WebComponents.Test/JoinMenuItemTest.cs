using Microsoft.AspNetCore.Components;

namespace JoinRpg.Common.WebComponents.Test;

public class JoinMenuItemTest
{
    /// <summary>
    /// Между иконкой и подписью пункта меню — пробел, а не склейка «иконкаПункт»: статическую
    /// разметку из одних пробелов (включая <text> </text>) Blazor вырезает (#5324).
    /// </summary>
    [Fact]
    public void IconIsSeparatedFromLabelWithSpace()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinMenuItem>(p => p
            .Add(x => x.Href, "/go")
            .Add(x => x.Label, "Пункт")
            .Add(x => x.Icon, JoinIconType.User));

        cut.Find("a").InnerHtml.ShouldContain("</svg> Пункт");
    }

    /// <summary>Без иконки подпись идёт с начала ссылки — без ведущего пробела.</summary>
    [Fact]
    public void WithoutIcon_LabelStartsImmediately()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinMenuItem>(p => p
            .Add(x => x.Href, "/go")
            .Add(x => x.Label, "Пункт"));

        cut.Find("a").InnerHtml.Trim().ShouldBe("Пункт");
    }

    [Fact]
    public void AdditionalAttributes_GoToLink_ClassIsAppended()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinMenuItem>(p => p
            .Add(x => x.Href, "/go")
            .Add(x => x.Label, "Пункт")
            .AddUnmatched("target", "_blank")
            .AddUnmatched("rel", "noopener")
            .AddUnmatched("class", "extra"));

        var link = cut.Find("li > a");
        link.GetAttribute("href").ShouldBe("/go");
        link.GetAttribute("target").ShouldBe("_blank");
        link.GetAttribute("rel").ShouldBe("noopener");
        link.ClassList.ShouldBe(["join-menu-item__link", "extra"], ignoreOrder: true);
    }

    /// <summary>Неактивный пункт — без href (не переходит и не фокусируется), с aria-disabled.</summary>
    [Fact]
    public void Disabled_RendersLinkWithoutHref()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinMenuItem>(p => p
            .Add(x => x.Href, "/go")
            .Add(x => x.Label, "Пункт")
            .Add(x => x.Disabled, true));

        var link = cut.Find("a");
        link.HasAttribute("href").ShouldBeFalse();
        link.GetAttribute("aria-disabled").ShouldBe("true");
        link.GetAttribute("role").ShouldBe("link");
    }

    /// <summary>href из AdditionalAttributes не возвращает активность неактивному пункту.</summary>
    [Fact]
    public void Disabled_IgnoresHrefFromAdditionalAttributes()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinMenuItem>(p => p
            .Add(x => x.Label, "Пункт")
            .Add(x => x.Disabled, true)
            .AddUnmatched("HREF", "/go"));

        cut.Find("a").HasAttribute("href").ShouldBeFalse();
    }

    [Fact]
    public void OnClick_Interactive_InvokesHandler()
    {
        using var ctx = new BunitContext();
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        var clicked = 0;
        var cut = ctx.Render<JoinMenuItem>(p => p
            .Add(x => x.Label, "Пункт")
            .Add(x => x.OnClick, () => clicked++));

        var link = cut.Find("a");
        link.HasAttribute("aria-disabled").ShouldBeFalse();
        link.Click();
        clicked.ShouldBe(1);
    }

    /// <summary>До загрузки WebAssembly нажатие некому обработать — пункт с OnClick неактивен.</summary>
    [Fact]
    public void OnClick_BeforeWebAssemblyLoads_IsInactive()
    {
        using var ctx = new BunitContext();
        ctx.SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        var cut = ctx.Render<JoinMenuItem>(p => p
            .Add(x => x.Label, "Пункт")
            .Add(x => x.OnClick, () => { }));

        var link = cut.Find("a");
        link.HasAttribute("href").ShouldBeFalse();
        link.GetAttribute("aria-disabled").ShouldBe("true");
    }

    [Fact]
    public void DisabledWithOnClick_DoesNotInvokeHandler()
    {
        using var ctx = new BunitContext();
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        var cut = ctx.Render<JoinMenuItem>(p => p
            .Add(x => x.Label, "Пункт")
            .Add(x => x.Disabled, true)
            .Add(x => x.OnClick, () => throw new InvalidOperationException("не должен вызываться")));

        Should.Throw<MissingEventHandlerException>(() => cut.Find("a").Click());
    }

    [Fact]
    public void BothHrefAndOnClick_Throws()
    {
        using var ctx = new BunitContext();
        Should.Throw<InvalidOperationException>(() => ctx.Render<JoinMenuItem>(p => p
            .Add(x => x.Label, "Пункт")
            .Add(x => x.Href, "/go")
            .Add(x => x.OnClick, () => { })));
    }

    [Fact]
    public void NeitherHrefNorOnClick_Throws()
    {
        using var ctx = new BunitContext();
        Should.Throw<InvalidOperationException>(() => ctx.Render<JoinMenuItem>(p => p
            .Add(x => x.Label, "Пункт")));
    }
}
