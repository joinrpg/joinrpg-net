using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// Контракт <see cref="JoinButton"/>: адрес и вариант под именами из стандарта 9, склейка <c>class</c>,
/// неактивная ссылка, состояние после нажатия, подтверждение и поведение без интерактивности.
/// </summary>
public class JoinButtonBehaviorTest
{
    private static BunitContext CreateContext(bool interactive = true)
    {
        var ctx = new BunitContext();
        ctx.Services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        ctx.Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        var joinDialogModule = ctx.JSInterop.SetupModule("./_content/JoinRpg.Common.WebComponents/component-interop.js");
        joinDialogModule.SetupVoid("showModal", _ => true);
        joinDialogModule.SetupVoid("closeModal", _ => true);
        ctx.SetRendererInfo(new RendererInfo(interactive ? "WebAssembly" : "Static", isInteractive: interactive));
        return ctx;
    }

    [Theory]
    [InlineData(null)]
    [InlineData("/somewhere")]
    public void ClassFromAttributes_IsAppendedToOwnClasses(string? href)
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinButton>(p => p
            .Add(x => x.Label, "Кнопка")
            .Add(x => x.Variation, VariationStyleEnum.Danger)
            .Add(x => x.Href, href)
            .AddUnmatched("class", "my-extra"));

        var classes = cut.Find(href is null ? "button" : "a").ClassList;
        classes.ShouldContain("join-button");
        classes.ShouldContain("join-button--danger");
        classes.ShouldContain("my-extra");
    }

#pragma warning disable CS0618 // Устаревшие синонимы работают, пока живы
    [Fact]
    public void ObsoleteStyle_StillSetsVariation()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinButton>(p => p
            .Add(x => x.Label, "Кнопка")
            .Add(x => x.Style, VariationStyleEnum.Success));

        cut.Find("button").ClassList.ShouldContain("join-button--success");
    }

    [Fact]
    public void ObsoleteLink_StillRendersLink()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinButton>(p => p
            .Add(x => x.Label, "Ссылка")
            .Add(x => x.Link, "/old"));

        cut.Find("a").GetAttribute("href").ShouldBe("/old");
    }
#pragma warning restore CS0618

    [Fact]
    public void Link_HasNoTypeAttribute()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinButton>(p => p
            .Add(x => x.Label, "Ссылка")
            .Add(x => x.Href, "/x"));

        var link = cut.Find("a");
        link.GetAttribute("href").ShouldBe("/x");
        link.HasAttribute("type").ShouldBeFalse();
        link.HasAttribute("aria-disabled").ShouldBeFalse();
    }

    [Fact]
    public void DisabledHref_IsInactiveLink_NotButton()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinButton>(p => p
            .Add(x => x.Label, "Ссылка")
            .Add(x => x.Href, "/x")
            .Add(x => x.Disabled, true)
            .AddUnmatched("target", "_blank"));

        cut.FindAll("button").ShouldBeEmpty();
        var link = cut.Find("a");
        link.HasAttribute("href").ShouldBeFalse();
        link.GetAttribute("aria-disabled").ShouldBe("true");
        link.GetAttribute("tabindex").ShouldBe("-1");
        link.GetAttribute("target").ShouldBe("_blank");
    }

    [Fact]
    public async Task EnterDisabledState_SurvivesParentRerender()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinButton>(p => p
            .Add(x => x.Label, "Один раз")
            .Add(x => x.OnClick, (ButtonClickEventArgs args) =>
            {
                args.ExitProgressState = true;
                args.EnterDisabledState = true;
            }));

        await cut.Find("button").ClickAsync(new MouseEventArgs());
        cut.Render();

        cut.Find("button").HasAttribute("disabled").ShouldBeTrue();
    }

    [Fact]
    public async Task ParentRerenderDuringOnClick_KeepsProgress()
    {
        using var ctx = CreateContext();
        var work = new TaskCompletionSource();
        var cut = ctx.Render<JoinButton>(p => p
            .Add(x => x.Label, "Сохранить")
            .Add(x => x.ProgressLabel, "Сохраняем")
            .Add(x => x.OnClick, async (ButtonClickEventArgs args) =>
            {
                await work.Task;
                args.ExitProgressState = true;
            }));

        var click = cut.Find("button").ClickAsync(new MouseEventArgs());
        cut.Render();

        cut.Find("button").TextContent.ShouldContain("Сохраняем");

        work.SetResult();
        await click;
        cut.Find("button").TextContent.ShouldNotContain("Сохраняем");
    }

    [Fact]
    public async Task AutoConfirm_Yes_InvokesOnClick()
    {
        using var ctx = CreateContext();
        var clicked = false;
        var cut = ctx.Render<JoinButton>(p => p
            .Add(x => x.Label, "Удалить всё")
            .Add(x => x.AutoConfirm, true)
            .Add(x => x.AutoConfirmMessage, "Точно удалить?")
            .Add(x => x.OnClick, (ButtonClickEventArgs _) => clicked = true));

        var click = cut.Find("button").ClickAsync(new MouseEventArgs());
        await cut.FindAll("dialog button").Single(b => b.TextContent.Contains("Удалить всё")).ClickAsync(new MouseEventArgs());
        await cut.Find("dialog").TriggerEventAsync("onclose", EventArgs.Empty);
        await click;

        clicked.ShouldBeTrue();
    }

    [Fact]
    public async Task AutoConfirm_No_DoesNotInvokeOnClick_AndExitsProgress()
    {
        using var ctx = CreateContext();
        var clicked = false;
        var cut = ctx.Render<JoinButton>(p => p
            .Add(x => x.Label, "Удалить всё")
            .Add(x => x.ProgressLabel, "Удаляем")
            .Add(x => x.AutoConfirm, true)
            .Add(x => x.AutoConfirmMessage, "Точно удалить?")
            .Add(x => x.OnClick, (ButtonClickEventArgs _) => clicked = true));

        var click = cut.Find("button").ClickAsync(new MouseEventArgs());
        await cut.FindAll("dialog button").Single(b => b.TextContent.Contains("Отменить")).ClickAsync(new MouseEventArgs());
        await cut.Find("dialog").TriggerEventAsync("onclose", EventArgs.Empty);
        await click;

        clicked.ShouldBeFalse();
        cut.FindAll("button").First().TextContent.ShouldNotContain("Удаляем");
    }

    /// <summary>Esc и крестик закрывают окно подтверждения без кнопки — это отказ.</summary>
    [Fact]
    public async Task AutoConfirm_ClosedWithoutButton_DoesNotInvokeOnClick()
    {
        using var ctx = CreateContext();
        var clicked = false;
        var cut = ctx.Render<JoinButton>(p => p
            .Add(x => x.Label, "Удалить всё")
            .Add(x => x.AutoConfirm, true)
            .Add(x => x.AutoConfirmMessage, "Точно удалить?")
            .Add(x => x.OnClick, (ButtonClickEventArgs _) => clicked = true));

        var click = cut.Find("button").ClickAsync(new MouseEventArgs());
        await cut.Find("dialog").TriggerEventAsync("onclose", EventArgs.Empty);
        await click;

        clicked.ShouldBeFalse();
    }

    [Fact]
    public void WithoutInteractivity_OnClickButtonIsDisabled()
    {
        using var ctx = CreateContext(interactive: false);
        var cut = ctx.Render<JoinButton>(p => p
            .Add(x => x.Label, "Проверить")
            .Add(x => x.OnClick, (ButtonClickEventArgs _) => { }));

        cut.Find("button").HasAttribute("disabled").ShouldBeTrue();
    }

    [Fact]
    public void WithoutInteractivity_SubmitAndLinkWork()
    {
        using var ctx = CreateContext(interactive: false);
        var submit = ctx.Render<JoinButton>(p => p
            .Add(x => x.Label, "Сохранить")
            .Add(x => x.Submit, true));
        var link = ctx.Render<JoinButton>(p => p
            .Add(x => x.Label, "Перейти")
            .Add(x => x.Href, "/x"));

        submit.Find("button").HasAttribute("disabled").ShouldBeFalse();
        submit.Find("button").GetAttribute("type").ShouldBe("submit");
        link.Find("a").GetAttribute("href").ShouldBe("/x");
    }
}
