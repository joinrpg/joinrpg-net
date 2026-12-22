using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// Контракт <see cref="JoinMessageDialog"/>: заголовок, кнопки и иконка по виду сообщения, цвет иконки из
/// <see cref="JoinMessageDialog.Variation"/>, текстовая альтернатива иконки, прочие атрибуты и поведение без
/// интерактивности. Диалог подтверждения по умолчанию показывает «Да»/«Нет» без кнопки Cancel. Раньше
/// <see cref="JoinMessageDialog.ShowBoolModalAsync"/> считал отказом только кнопку Cancel,
/// и «Нет» или Esc подтверждали действие (#6462).
/// </summary>
public class JoinMessageDialogTest
{
    private static BunitContext NewContext(bool interactive = true)
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.SetRendererInfo(new RendererInfo(interactive ? "WebAssembly" : "Static", isInteractive: interactive));
        return ctx;
    }

    private static readonly RenderFragment Message = b => b.AddContent(0, "Текст сообщения");

    private static IReadOnlyList<string> ButtonLabels(IRenderedComponent<JoinMessageDialog> cut)
        => [.. cut.FindAll(".join-dialog__footer button").Select(b => b.TextContent.Trim())];

    [Theory]
    [InlineData(MessageDialogType.Confirmation, "Необходимо подтверждение", new[] { "Да", "Нет" })]
    [InlineData(MessageDialogType.Fail, "Ошибка", new[] { "Понятно" })]
    [InlineData(MessageDialogType.None, "Сообщение", new[] { "Понятно" })]
    public void Defaults_DependOnType(MessageDialogType type, string caption, string[] buttons)
    {
        using var ctx = NewContext();
        var cut = ctx.Render<JoinMessageDialog>(p => p
            .Add(x => x.Type, type)
            .Add(x => x.ChildContent, Message));

        cut.Find(".join-dialog__caption").TextContent.ShouldBe(caption);
        ButtonLabels(cut).ShouldBe(buttons);
    }

    [Fact]
    public void CaptionAndButtons_ReplaceDefaults()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<JoinMessageDialog>(p => p
            .Add(x => x.Type, MessageDialogType.Confirmation)
            .Add(x => x.Caption, "Выход из игры")
            .Add(x => x.Buttons, [new DialogButton("ghost", "Остаться призраком")])
            .Add(x => x.ChildContent, Message));

        cut.Find(".join-dialog__caption").TextContent.ShouldBe("Выход из игры");
        ButtonLabels(cut).ShouldBe(["Остаться призраком"]);
    }

    /// <summary>Вид сообщения не должен передаваться только цветом и картинкой: диктору нужно его название.</summary>
    [Theory]
    [InlineData(MessageDialogType.Confirmation, "Вопрос")]
    [InlineData(MessageDialogType.Information, "Информация")]
    [InlineData(MessageDialogType.Success, "Успех")]
    [InlineData(MessageDialogType.Alert, "Внимание")]
    [InlineData(MessageDialogType.Fail, "Ошибка")]
    public void Icon_HasTextAlternativeOfType(MessageDialogType type, string label)
    {
        using var ctx = NewContext();
        var cut = ctx.Render<JoinMessageDialog>(p => p
            .Add(x => x.Type, type)
            .Add(x => x.Caption, "Свой заголовок")
            .Add(x => x.ChildContent, Message));

        var icon = cut.Find(".join-message-dialog__icon");
        icon.GetAttribute("role").ShouldBe("img");
        icon.GetAttribute("aria-label").ShouldBe(label);
    }

    [Fact]
    public void IconLabel_ReplacesDefault()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<JoinMessageDialog>(p => p
            .Add(x => x.Type, MessageDialogType.Fail)
            .Add(x => x.IconLabel, "Сбой оплаты")
            .Add(x => x.ChildContent, Message));

        cut.Find(".join-message-dialog__icon").GetAttribute("aria-label").ShouldBe("Сбой оплаты");
    }

    [Fact]
    public void None_HasNoIcon()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<JoinMessageDialog>(p => p
            .Add(x => x.Type, MessageDialogType.None)
            .Add(x => x.ChildContent, Message));

        cut.FindAll(".join-message-dialog__icon").ShouldBeEmpty();
    }

    [Theory]
    [InlineData(MessageDialogType.Confirmation, null, "join-message-dialog__icon--info")]
    [InlineData(MessageDialogType.Alert, null, "join-message-dialog__icon--warning")]
    [InlineData(MessageDialogType.Confirmation, VariationStyleEnum.Danger, "join-message-dialog__icon--danger")]
    public void IconColor_FromVariationOrType(MessageDialogType type, VariationStyleEnum? variation, string modifier)
    {
        using var ctx = NewContext();
        var cut = ctx.Render<JoinMessageDialog>(p => p
            .Add(x => x.Type, type)
            .Add(x => x.Variation, variation)
            .Add(x => x.ChildContent, Message));

        var classes = cut.Find(".join-message-dialog__icon").ClassList;
        classes.Where(c => c.StartsWith("join-message-dialog__icon--", StringComparison.Ordinal)).ShouldBe([modifier]);
    }

    [Fact]
    public void AdditionalAttributes_GoToDialog_ClassIsAppended()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<JoinMessageDialog>(p => p
            .Add(x => x.ChildContent, Message)
            .AddUnmatched("id", "move-error")
            .AddUnmatched("class", "my-extra"));

        var dialog = cut.Find("dialog");
        dialog.Id.ShouldBe("move-error");
        dialog.ClassList.ShouldContain("join-dialog");
        dialog.ClassList.ShouldContain("join-message-dialog");
        dialog.ClassList.ShouldContain("my-extra");
    }

    /// <summary>
    /// Атрибуты передаются в компонент JoinDialog, и Razor сопоставил бы ключ с его параметром: так подменялись бы
    /// кнопки окна. Такой ключ — ошибка разработчика, а не молча изменённое поведение.
    /// </summary>
    [Fact]
    public void AdditionalAttributes_JoinDialogParameter_Throws()
    {
        using var ctx = NewContext();

        _ = Should.Throw<InvalidOperationException>(() => ctx.Render<JoinMessageDialog>(p => p
            .Add(x => x.ChildContent, Message)
            .AddUnmatched("ShowCloseButton", false)));
    }

    /// <summary>
    /// До загрузки WebAssembly окно закрыто, открыть его из кода нельзя, а кнопка «Да» неактивна —
    /// нажатие пропало бы.
    /// </summary>
    [Fact]
    public async Task NonInteractive_CannotBeShown_ConfirmButtonDisabled()
    {
        using var ctx = NewContext(interactive: false);
        var cut = RenderConfirmation(ctx);

        cut.Find("dialog").HasAttribute("open").ShouldBeFalse();
        cut.FindAll(".join-dialog__footer button").Single(b => b.TextContent.Contains("Да"))
            .HasAttribute("disabled").ShouldBeTrue();
        _ = await Should.ThrowAsync<InvalidOperationException>(() => cut.InvokeAsync(() => cut.Instance.ShowBoolModalAsync()));
    }

    private static IRenderedComponent<JoinMessageDialog> RenderConfirmation(BunitContext ctx)
        => ctx.Render<JoinMessageDialog>(p => p
            .Add(x => x.Type, MessageDialogType.Confirmation)
            .Add(x => x.ChildContent, (RenderFragment)(b => b.AddContent(0, "Удалить?"))));

    private static async Task<bool> ClickAndClose(IRenderedComponent<JoinMessageDialog> cut, string buttonText)
    {
        var shown = cut.InvokeAsync(() => cut.Instance.ShowBoolModalAsync());
        var button = cut.FindAll(".join-dialog__footer button").Single(b => b.TextContent.Contains(buttonText));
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

    /// <summary>
    /// Окно подтверждения на <see cref="DialogButtons.ConfirmCancel"/>, как у <c>AutoConfirm</c>: кнопка
    /// подтверждения — согласие, «Отменить» — отказ.
    /// </summary>
    [Theory]
    [InlineData("Удалить", true)]
    [InlineData("Отменить", false)]
    public async Task ConfirmCancel_ConfirmReturnsTrue_CancelReturnsFalse(string buttonText, bool expected)
    {
        using var ctx = NewContext();
        var cut = ctx.Render<JoinMessageDialog>(p => p
            .Add(x => x.Type, MessageDialogType.Confirmation)
            .Add(x => x.Buttons, DialogButtons.ConfirmCancel(new DialogButton("delete", "Удалить")))
            .Add(x => x.ChildContent, (RenderFragment)(b => b.AddContent(0, "Удалить?"))));

        ButtonLabels(cut).ShouldBe(["Удалить", "Отменить"]);
        (await ClickAndClose(cut, buttonText)).ShouldBe(expected);
    }
}
