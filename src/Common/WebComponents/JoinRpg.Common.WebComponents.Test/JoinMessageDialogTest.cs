using JoinRpg.Common.WebComponents.Dialog;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// Диалог подтверждения по умолчанию показывает «Да»/«Нет» без кнопки Cancel. Раньше
/// <see cref="JoinMessageDialog.ShowBoolModalAsync"/> считал отказом только кнопку Cancel,
/// и «Нет» или Esc подтверждали действие (#6462).
/// </summary>
public class JoinMessageDialogTest
{
    private static BunitContext NewContext()
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        return ctx;
    }

    private static IRenderedComponent<JoinMessageDialog> RenderConfirmation(BunitContext ctx)
        => ctx.Render<JoinMessageDialog>(p => p
            .Add(x => x.Type, MessageDialogType.Confirmation)
            .Add(x => x.ChildContent, (RenderFragment)(b => b.AddContent(0, "Удалить?"))));

    private static async Task<bool> ClickAndClose(IRenderedComponent<JoinMessageDialog> cut, string buttonText)
    {
        var shown = cut.InvokeAsync(() => cut.Instance.ShowBoolModalAsync());
        var button = cut.FindAll(".join-dialog-footer button").Single(b => b.TextContent.Contains(buttonText));
        await button.ClickAsync(new MouseEventArgs());
        await cut.Find("dialog").TriggerEventAsync("onclose", EventArgs.Empty);
        return await shown;
    }

    [Fact]
    public async Task Confirmation_Yes_ReturnsTrue()
    {
        using var ctx = NewContext();
        var cut = RenderConfirmation(ctx);

        (await ClickAndClose(cut, "Да")).ShouldBeTrue();
    }

    [Fact]
    public async Task Confirmation_No_ReturnsFalse()
    {
        using var ctx = NewContext();
        var cut = RenderConfirmation(ctx);

        (await ClickAndClose(cut, "Нет")).ShouldBeFalse();
    }

    /// <summary>Esc, крестик и закрытие извне приходят как событие close без нажатой кнопки.</summary>
    [Fact]
    public async Task Confirmation_ClosedWithoutButton_ReturnsFalse()
    {
        using var ctx = NewContext();
        var cut = RenderConfirmation(ctx);

        var shown = cut.InvokeAsync(() => cut.Instance.ShowBoolModalAsync());
        await cut.Find("dialog").TriggerEventAsync("onclose", EventArgs.Empty);

        (await shown).ShouldBeFalse();
    }
}
