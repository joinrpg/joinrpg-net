using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace JoinRpg.Common.WebComponents.Test;

public class JoinDialogTest
{
    private const string ModulePath = "./_content/JoinRpg.Common.WebComponents/component-interop.js";

    private static readonly RenderFragment Body = b => b.AddContent(0, "Диалог");

    private static BunitContext CreateContext(bool interactive = true, ILogger<JoinDialog>? logger = null)
    {
        var ctx = new BunitContext();
        ctx.Services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        ctx.Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        if (logger is not null)
        {
            ctx.Services.AddSingleton(logger);
        }
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.SetRendererInfo(new RendererInfo(interactive ? "WebAssembly" : "Static", isInteractive: interactive));
        return ctx;
    }

    /// <summary>
    /// Родитель получает <c>OnAfterRenderAsync</c> раньше дочернего диалога, то есть до того, как
    /// диалог успел бы загрузить свой JS-модуль. Открыть диалог оттуда всё равно должно получиться —
    /// так страница комнат сама предлагает добавить комнаты, если их ещё нет.
    /// </summary>
    [Fact]
    public void CanBeOpenedFromParentOnAfterRender()
    {
        using var ctx = CreateContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Strict;
        var module = ctx.JSInterop.SetupModule(ModulePath);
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
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinDialog>(parameters => parameters
            .Add(d => d.ChildContent, Body)
            .Add(d => d.FooterContent, (RenderFragment)(b => b.AddContent(0, "Свои кнопки"))));

        cut.Find(".join-dialog__footer").TextContent.ShouldContain("Свои кнопки");
    }

    [Fact]
    public void HasNoFooterWithoutButtonsAndFooterContent()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinDialog>(parameters => parameters
            .Add(d => d.ChildContent, Body));

        cut.FindAll(".join-dialog__footer").ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Сохранить", true)]
    [InlineData("Отменить", false)]
    public async Task ShowBoolModal_WithCancelPreset_CancelReturnsFalse(string buttonText, bool expected)
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinDialog>(parameters => parameters
            .Add(d => d.ChildContent, Body)
            .Add(d => d.Buttons, DialogButtons.SaveCancel));

        var shown = cut.InvokeAsync(() => cut.Instance.ShowBoolModalAsync());
        await cut.FindAll(".join-dialog__footer button").Single(b => b.TextContent.Contains(buttonText))
            .ClickAsync(new MouseEventArgs());
        await cut.Find("dialog").TriggerEventAsync("onclose", EventArgs.Empty);

        (await shown).ShouldBe(expected);
    }

    [Fact]
    public async Task ShowBoolModal_WithCancelPreset_ClosedWithoutButtonReturnsFalse()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinDialog>(parameters => parameters
            .Add(d => d.ChildContent, Body)
            .Add(d => d.Buttons, DialogButtons.SaveCancel));

        var shown = cut.InvokeAsync(() => cut.Instance.ShowBoolModalAsync());
        await cut.Find("dialog").TriggerEventAsync("onclose", EventArgs.Empty);

        (await shown).ShouldBeFalse();
    }

    /// <summary>Кнопка отмены от прежнего набора кнопок не должна пережить смену <see cref="JoinDialog.Buttons"/>.</summary>
    [Fact]
    public async Task ShowBoolModal_AfterButtonsReplacedWithoutCancel_Throws()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinDialog>(parameters => parameters
            .Add(d => d.ChildContent, Body)
            .Add(d => d.Buttons, DialogButtons.SaveCancel));

        cut.Render(parameters => parameters
            .Add(d => d.ChildContent, Body)
            .Add(d => d.Buttons, [new DialogButton(ButtonPreset.Ok), new DialogButton(ButtonPreset.Save)]));

        _ = await Should.ThrowAsync<InvalidOperationException>(() => cut.InvokeAsync(() => cut.Instance.ShowBoolModalAsync()));
    }

    /// <summary>Раньше блок кнопок слева переживал смену набора, в котором левых кнопок уже нет.</summary>
    [Fact]
    public void ButtonsReplaced_OldAlignmentGroupDisappears()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinDialog>(parameters => parameters
            .Add(d => d.ChildContent, Body)
            .Add(d => d.Buttons, [new DialogButton(ButtonPreset.Ok, DialogButtonAlignment.Left), new DialogButton(ButtonPreset.Save)]));

        cut.Render(parameters => parameters
            .Add(d => d.ChildContent, Body)
            .Add(d => d.Buttons, [new DialogButton(ButtonPreset.Save)]));

        cut.FindAll(".join-dialog__footer button").ShouldHaveSingleItem();
    }

    /// <summary>Без кнопки отмены обе кнопки означали бы «да» — такой диалог не годится для вопроса да/нет.</summary>
    [Fact]
    public async Task ShowBoolModal_WithoutCancelButton_Throws()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinDialog>(parameters => parameters
            .Add(d => d.ChildContent, Body)
            .Add(d => d.Buttons, [new DialogButton(ButtonPreset.Ok), new DialogButton(ButtonPreset.Save)]));

        _ = await Should.ThrowAsync<InvalidOperationException>(() => cut.InvokeAsync(() => cut.Instance.ShowBoolModalAsync()));
    }

    /// <summary>
    /// Асинхронный <see cref="JoinDialog.OnClose"/> раньше не await'ился: результат <see cref="JoinDialog.ShowModalAsync"/>
    /// приходил, пока обработчик ещё работал.
    /// </summary>
    [Fact]
    public async Task ShowModalAsync_CompletesAfterAsyncOnClose()
    {
        using var ctx = CreateContext();
        var handlerRelease = new TaskCompletionSource();
        var handlerFinished = false;
        var cut = ctx.Render<JoinDialog>(parameters => parameters
            .Add(d => d.ChildContent, Body)
            .Add(d => d.OnClose, async (DialogCloseEventArgs _) =>
            {
                await handlerRelease.Task;
                handlerFinished = true;
            }));

        var shown = cut.InvokeAsync(() => cut.Instance.ShowModalAsync());
        var closed = cut.Find("dialog").TriggerEventAsync("onclose", EventArgs.Empty);

        shown.IsCompleted.ShouldBeFalse();
        handlerRelease.SetResult();
        await closed;

        (await shown).ShouldBe(nameof(ButtonPreset.Cancel));
        handlerFinished.ShouldBeTrue();
    }

    /// <summary>
    /// Обработчик <see cref="JoinDialog.OnClose"/> может снова открыть окно (показать его ещё раз после ошибки):
    /// новая сессия не ждёт окончания старой и не получает её результат.
    /// </summary>
    [Fact]
    public async Task OnClose_CanReopenDialog()
    {
        using var ctx = CreateContext();
        JoinDialog dialog = null!;
        Task<string>? reopened = null;
        var cut = ctx.Render<JoinDialog>(parameters => parameters
            .Add(d => d.ChildContent, Body)
            .Add(d => d.OnClose, (DialogCloseEventArgs _) => { reopened ??= dialog.ShowModalAsync(); }));
        dialog = cut.Instance;

        var shown = cut.InvokeAsync(() => dialog.ShowModalAsync());
        await cut.Find("dialog").TriggerEventAsync("onclose", EventArgs.Empty);

        (await shown).ShouldBe(nameof(ButtonPreset.Cancel));
        reopened.ShouldNotBeNull().IsCompleted.ShouldBeFalse();
    }

    /// <summary>Исключение асинхронного <see cref="JoinDialog.OnClose"/> логируется, а не теряется, и окно не зависает.</summary>
    [Fact]
    public async Task AsyncOnCloseException_IsLogged()
    {
        var logger = new RecordingLogger<JoinDialog>();
        using var ctx = CreateContext(logger: logger);
        var cut = ctx.Render<JoinDialog>(parameters => parameters
            .Add(d => d.ChildContent, Body)
            .Add(d => d.OnClose, async (DialogCloseEventArgs _) =>
            {
                await Task.Yield();
                throw new InvalidOperationException("Сбой обработчика");
            }));

        var shown = cut.InvokeAsync(() => cut.Instance.ShowModalAsync());
        await cut.Find("dialog").TriggerEventAsync("onclose", EventArgs.Empty);

        (await shown).ShouldBe(nameof(ButtonPreset.Cancel));
        logger.Errors.ShouldHaveSingleItem().Message.ShouldBe("Сбой обработчика");
    }

    [Fact]
    public void Caption_IsHeadingThatNamesDialog()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinDialog>(parameters => parameters
            .Add(d => d.ChildContent, Body)
            .Add(d => d.Caption, "Новый расход"));

        var heading = cut.Find("h2.join-dialog__caption");
        heading.TextContent.ShouldBe("Новый расход");
        cut.Find("dialog").GetAttribute("aria-labelledby").ShouldBe(heading.Id);
    }

    [Fact]
    public void HeadingLevel_ChangesCaptionTag()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinDialog>(parameters => parameters
            .Add(d => d.ChildContent, Body)
            .Add(d => d.Caption, "Новый расход")
            .Add(d => d.HeadingLevel, 4));

        cut.Find(".join-dialog__caption").TagName.ShouldBe("H4");
    }

    /// <summary>Раньше строка записывалась в <see cref="JoinDialog.CaptionContent"/> и оставалась в шапке после сброса.</summary>
    [Fact]
    public void CaptionResetToNull_RemovesHeading()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinDialog>(parameters => parameters
            .Add(d => d.ChildContent, Body)
            .Add(d => d.Caption, "Новый расход"));

        cut.Render(parameters => parameters
            .Add(d => d.ChildContent, Body)
            .Add(d => d.Caption, null));

        cut.FindAll(".join-dialog__caption").ShouldBeEmpty();
        cut.Find("dialog").HasAttribute("aria-labelledby").ShouldBeFalse();
    }

    [Fact]
    public void CaptionContentWithCaption_ShowsMarkupAndUsesCaptionAsName()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinDialog>(parameters => parameters
            .Add(d => d.ChildContent, Body)
            .Add(d => d.Caption, "Расход")
            .Add(d => d.CaptionContent, (RenderFragment)(b => b.AddMarkupContent(0, "<b>Расход</b> на реквизит"))));

        cut.Find(".join-dialog__caption b").TextContent.ShouldBe("Расход");
        var dialog = cut.Find("dialog");
        dialog.GetAttribute("aria-label").ShouldBe("Расход");
        dialog.HasAttribute("aria-labelledby").ShouldBeFalse();
    }

    [Fact]
    public void CloseButton_HasRussianLabel()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinDialog>(parameters => parameters
            .Add(d => d.ChildContent, Body));

        cut.Find(".join-dialog__close").GetAttribute("aria-label").ShouldBe("Закрыть");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DisableSubmit_DisablesAllButCancel(bool useObsoleteName)
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinDialog>(parameters =>
        {
            _ = parameters
                .Add(d => d.ChildContent, Body)
                .Add(d => d.Buttons, DialogButtons.SaveCancel);
#pragma warning disable CS0618 // Проверяем и устаревший синоним
            _ = useObsoleteName ? parameters.Add(d => d.DisableSumbit, true) : parameters.Add(d => d.DisableSubmit, true);
#pragma warning restore CS0618
        });

        var buttons = cut.FindAll(".join-dialog__footer button");
        buttons.Single(b => b.TextContent.Contains("Сохранить")).HasAttribute("disabled").ShouldBeTrue();
        buttons.Single(b => b.TextContent.Contains("Отменить")).HasAttribute("disabled").ShouldBeFalse();
    }

    [Fact]
    public void AdditionalAttributes_MergeClassAndStyle()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinDialog>(parameters => parameters
            .Add(d => d.ChildContent, Body)
            .Add(d => d.Width, "600px")
            .AddUnmatched("class", "payment-dialog")
            .AddUnmatched("style", "color: inherit")
            .AddUnmatched("id", "add-payment-type")
            .AddUnmatched("data-test", "1"));

        var dialog = cut.Find("dialog");
        dialog.ClassList.ShouldBe(["join-dialog", "payment-dialog"], ignoreOrder: true);
        dialog.GetAttribute("style").ShouldBe("width: 600px; color: inherit");
        dialog.Id.ShouldBe("add-payment-type");
        dialog.GetAttribute("data-test").ShouldBe("1");
    }

    /// <summary>
    /// Без интерактивности окно открывает lib.module.js по <c>data-join-dialog-open</c> с id окна, а закрывают
    /// крестик и кнопка отмены по <c>data-join-dialog-close</c> — поэтому они активны, а остальные кнопки
    /// (им нужен Blazor) неактивны.
    /// </summary>
    [Fact]
    public void NonInteractive_CanBeOpenedAndClosedByMarkup()
    {
        using var ctx = CreateContext(interactive: false);
        var cut = ctx.Render<JoinDialog>(parameters => parameters
            .Add(d => d.ChildContent, Body)
            .Add(d => d.Caption, "Добавить тип оплаты")
            .Add(d => d.Buttons, DialogButtons.SaveCancel)
            .AddUnmatched("id", "add-payment-type"));

        cut.Find("dialog").Id.ShouldBe("add-payment-type");
        cut.Find(".join-dialog__close").HasAttribute("data-join-dialog-close").ShouldBeTrue();

        var buttons = cut.FindAll(".join-dialog__footer button");
        var cancel = buttons.Single(b => b.TextContent.Contains("Отменить"));
        cancel.HasAttribute("data-join-dialog-close").ShouldBeTrue();
        cancel.HasAttribute("disabled").ShouldBeFalse();
        var save = buttons.Single(b => b.TextContent.Contains("Сохранить"));
        save.HasAttribute("data-join-dialog-close").ShouldBeFalse();
        save.HasAttribute("disabled").ShouldBeTrue();
    }

    /// <summary>Раньше вызов без интерактивности падал внутри JS-интеропа, и ошибка только логировалась.</summary>
    [Fact]
    public void NonInteractive_ShowModalThrows()
    {
        using var ctx = CreateContext(interactive: false);
        var cut = ctx.Render<JoinDialog>(parameters => parameters
            .Add(d => d.ChildContent, Body));

        _ = Should.Throw<InvalidOperationException>(() => cut.Instance.ShowModal());
    }

    /// <summary>
    /// В интерактивном острове окно тоже можно открыть разметкой, минуя <see cref="JoinDialog.ShowModal"/>:
    /// его закрытие не должно падать на отсутствующей задаче-результате, а <see cref="JoinDialog.OnClose"/> вызывается.
    /// </summary>
    [Fact]
    public async Task OpenedByMarkup_CloseInvokesOnClose()
    {
        using var ctx = CreateContext();
        DialogCloseEventArgs? closeArgs = null;
        var cut = ctx.Render<JoinDialog>(parameters => parameters
            .Add(d => d.ChildContent, Body)
            .Add(d => d.Buttons, DialogButtons.SaveCancel)
            .Add(d => d.OnClose, (DialogCloseEventArgs args) => closeArgs = args));

        await cut.Find("dialog").TriggerEventAsync("onclose", EventArgs.Empty);

        closeArgs.ShouldNotBeNull().ButtonName.ShouldBe(nameof(ButtonPreset.Cancel));

        // И после этого окно открывается из кода как обычно
        var shown = cut.InvokeAsync(() => cut.Instance.ShowModalAsync());
        await cut.Find("dialog").TriggerEventAsync("onclose", EventArgs.Empty);
        (await shown).ShouldBe(nameof(ButtonPreset.Cancel));
    }

    private sealed class OpensDialogOnFirstRender : ComponentBase
    {
        private JoinDialog dialog = null!;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<JoinDialog>(0);
            builder.AddAttribute(1, nameof(JoinDialog.ChildContent), Body);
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

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<Exception> Errors { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel >= LogLevel.Error && exception is not null)
            {
                Errors.Add(exception);
            }
        }
    }
}
