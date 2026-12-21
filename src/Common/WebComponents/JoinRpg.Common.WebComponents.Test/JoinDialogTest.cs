using JoinRpg.Common.WebComponents.Dialog;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace JoinRpg.Common.WebComponents.Test;

public class JoinDialogTest
{
    /// <summary>
    /// Родитель получает <c>OnAfterRenderAsync</c> раньше дочернего диалога, то есть до того, как
    /// диалог успел бы загрузить свой JS-модуль. Открыть диалог оттуда всё равно должно получиться —
    /// так страница комнат сама предлагает добавить комнаты, если их ещё нет.
    /// </summary>
    [Fact]
    public void CanBeOpenedFromParentOnAfterRender()
    {
        using var ctx = new BunitContext();
        ctx.Services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        ctx.Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        var module = ctx.JSInterop.SetupModule("/_content/JoinRpg.Common.WebComponents/component-interop.js");
        _ = module.SetupVoid("showModal", _ => true);
        _ = module.SetupVoid("closeModal", _ => true);

        var cut = ctx.Render<OpensDialogOnFirstRender>();

        cut.WaitForAssertion(() => module.Invocations["showModal"].ShouldHaveSingleItem());
    }

    /// <summary>
    /// Свой футер вместо <see cref="JoinDialog.Buttons"/> нужен, когда кнопки не должны закрывать окно сразу —
    /// например, при отказе сервера окно остаётся открытым с введённым текстом.
    /// </summary>
    [Fact]
    public void RendersFooterContentWithoutButtons()
    {
        using var ctx = new BunitContext();
        ctx.Services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        ctx.Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        _ = ctx.JSInterop.SetupModule("/_content/JoinRpg.Common.WebComponents/component-interop.js");

        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        var cut = ctx.Render<JoinDialog>(parameters => parameters
            .Add(d => d.ChildContent, (RenderFragment)(b => b.AddContent(0, "Диалог")))
            .Add(d => d.FooterContent, (RenderFragment)(b => b.AddContent(0, "Свои кнопки"))));

        cut.Find(".join-dialog-footer").TextContent.ShouldContain("Свои кнопки");
    }

    [Fact]
    public void HasNoFooterWithoutButtonsAndFooterContent()
    {
        using var ctx = new BunitContext();
        ctx.Services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        ctx.Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        _ = ctx.JSInterop.SetupModule("/_content/JoinRpg.Common.WebComponents/component-interop.js");

        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        var cut = ctx.Render<JoinDialog>(parameters => parameters
            .Add(d => d.ChildContent, (RenderFragment)(b => b.AddContent(0, "Диалог"))));

        cut.FindAll(".join-dialog-footer").ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Сохранить", true)]
    [InlineData("Отменить", false)]
    public async Task ShowBoolModal_WithCancelPreset_CancelReturnsFalse(string buttonText, bool expected)
    {
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        var cut = ctx.Render<JoinDialog>(parameters => parameters
            .Add(d => d.ChildContent, (RenderFragment)(b => b.AddContent(0, "Диалог")))
            .Add(d => d.Buttons, DialogButtons.SaveCancel));

        var shown = cut.InvokeAsync(() => cut.Instance.ShowBoolModalAsync());
        await cut.FindAll(".join-dialog-footer button").Single(b => b.TextContent.Contains(buttonText))
            .ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
        await cut.Find("dialog").TriggerEventAsync("onclose", EventArgs.Empty);

        (await shown).ShouldBe(expected);
    }

    [Fact]
    public async Task ShowBoolModal_WithCancelPreset_ClosedWithoutButtonReturnsFalse()
    {
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        var cut = ctx.Render<JoinDialog>(parameters => parameters
            .Add(d => d.ChildContent, (RenderFragment)(b => b.AddContent(0, "Диалог")))
            .Add(d => d.Buttons, DialogButtons.SaveCancel));

        var shown = cut.InvokeAsync(() => cut.Instance.ShowBoolModalAsync());
        await cut.Find("dialog").TriggerEventAsync("onclose", EventArgs.Empty);

        (await shown).ShouldBeFalse();
    }

    /// <summary>Кнопка отмены от прежнего набора кнопок не должна пережить смену <see cref="JoinDialog.Buttons"/>.</summary>
    [Fact]
    public async Task ShowBoolModal_AfterButtonsReplacedWithoutCancel_Throws()
    {
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        var cut = ctx.Render<JoinDialog>(parameters => parameters
            .Add(d => d.ChildContent, (RenderFragment)(b => b.AddContent(0, "Диалог")))
            .Add(d => d.Buttons, DialogButtons.SaveCancel));

        cut.Render(parameters => parameters
            .Add(d => d.ChildContent, (RenderFragment)(b => b.AddContent(0, "Диалог")))
            .Add(d => d.Buttons, [new DialogButton(ButtonPreset.Ok), new DialogButton(ButtonPreset.Save)]));

        _ = await Should.ThrowAsync<InvalidOperationException>(() => cut.InvokeAsync(() => cut.Instance.ShowBoolModalAsync()));
    }

    /// <summary>Без кнопки отмены обе кнопки означали бы «да» — такой диалог не годится для вопроса да/нет.</summary>
    [Fact]
    public async Task ShowBoolModal_WithoutCancelButton_Throws()
    {
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        var cut = ctx.Render<JoinDialog>(parameters => parameters
            .Add(d => d.ChildContent, (RenderFragment)(b => b.AddContent(0, "Диалог")))
            .Add(d => d.Buttons, [new DialogButton(ButtonPreset.Ok), new DialogButton(ButtonPreset.Save)]));

        _ = await Should.ThrowAsync<InvalidOperationException>(() => cut.InvokeAsync(() => cut.Instance.ShowBoolModalAsync()));
    }

    private sealed class OpensDialogOnFirstRender : ComponentBase
    {
        private JoinDialog dialog = null!;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<JoinDialog>(0);
            builder.AddAttribute(1, nameof(JoinDialog.ChildContent), (RenderFragment)(b => b.AddContent(0, "Диалог")));
            builder.AddComponentReferenceCapture(2, reference => dialog = (JoinDialog)reference);
            builder.CloseComponent();
        }

        protected override void OnAfterRender(bool firstRender)
        {
            if (firstRender)
            {
                dialog.ShowModal();
            }
        }
    }
}
