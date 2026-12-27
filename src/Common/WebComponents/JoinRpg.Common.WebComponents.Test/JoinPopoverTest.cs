using Microsoft.AspNetCore.Components;

namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// Панель <see cref="JoinPopover"/> открывает сам браузер: контракт — атрибут <c>popover</c> и id, на который
/// ссылается <c>popovertarget</c> кнопки.
/// </summary>
public class JoinPopoverTest
{
    private static BunitContext CreateStaticContext()
    {
        var ctx = new BunitContext();
        ctx.SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        return ctx;
    }

    [Fact]
    public void Panel_IsNamedPopoverWithGivenId()
    {
        using var ctx = CreateStaticContext();

        var panel = ctx.Render<JoinPopover>(p => p
            .Add(x => x.Id, "contacts")
            .Add(x => x.Label, "Контакты")
            .AddChildContent("<a href=\"/user/1\">Вася</a>")).Find("#contacts");

        panel.GetAttribute("popover").ShouldBe("auto");
        panel.GetAttribute("role").ShouldBe("dialog");
        panel.GetAttribute("aria-label").ShouldBe("Контакты");
        panel.QuerySelector("a")!.TextContent.ShouldBe("Вася");
    }

    /// <summary>
    /// Панель открывает JoinButton на статической странице: атрибут должен дойти до самой кнопки, а не до
    /// обёртки, и кнопка не должна ждать интерактивности.
    /// </summary>
    [Fact]
    public void JoinButton_OpensPopoverWithoutInteractivity()
    {
        using var ctx = CreateStaticContext();

        var button = ctx.Render<JoinButton>(p => p
            .Add(x => x.Label, "Контакты")
            .Add(x => x.AutoProgress, false)
            .AddUnmatched("popovertarget", "contacts")).Find("button");

        button.GetAttribute("popovertarget").ShouldBe("contacts");
        button.GetAttribute("type").ShouldBe("button");
        button.HasAttribute("disabled").ShouldBeFalse();
    }
}
