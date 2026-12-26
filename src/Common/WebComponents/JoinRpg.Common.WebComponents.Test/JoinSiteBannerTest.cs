using Microsoft.AspNetCore.Components;

namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// Контракт <see cref="JoinSiteBanner"/>: без содержимого нет и плашки, крестик — обычная отправка формы.
/// </summary>
public class JoinSiteBannerTest
{
    [Fact]
    public void WithoutContent_RendersNothing()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinSiteBanner>(p => p.Add(x => x.DismissAction, "/site-banner/dismiss?bannerId=5"));

        cut.Markup.Trim().ShouldBeEmpty();
    }

    [Fact]
    public void WithoutDismissAction_CantBeClosed()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinSiteBanner>(p => p.AddChildContent("Объявление"));

        cut.FindAll("form, button").ShouldBeEmpty();
    }

    // Крестик обязан работать на статической странице без JS — значит, это обычная отправка формы
    [Fact]
    public void WithDismissAction_ClosesByPlainFormPost()
    {
        using var ctx = new BunitContext();
        ctx.Renderer.SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        var cut = ctx.Render<JoinSiteBanner>(p => p
            .AddChildContent("Объявление")
            .Add(x => x.DismissAction, "/site-banner/dismiss?bannerId=5"));

        var form = cut.Find("form[data-join-site-banner-dismiss]");
        form.GetAttribute("method").ShouldBe("post");
        form.GetAttribute("action").ShouldBe("/site-banner/dismiss?bannerId=5");
        var button = form.QuerySelector("button[type=submit]").ShouldNotBeNull();
        button.GetAttribute("aria-label").ShouldBe("Закрыть объявление");
        button.HasAttribute("disabled").ShouldBeFalse();
    }

    [Fact]
    public void AdditionalAttributes_GoToRoot_ClassIsAppended()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinSiteBanner>(p => p
            .AddChildContent("Объявление")
            .AddUnmatched("id", "banner")
            .AddUnmatched("data-test", "x")
            .AddUnmatched("class", "extra"));

        var root = cut.Find("div.join-site-banner");
        root.Id.ShouldBe("banner");
        root.GetAttribute("data-test").ShouldBe("x");
        root.ClassList.ShouldBe(["join-site-banner", "extra"], ignoreOrder: true);
    }
}
