using System.Reflection;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;

namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// Контракт <see cref="JoinFormDialog{TViewModel}"/>: отправка невалидной формы показывает ошибки, результат
/// <see cref="JoinFormDialog{TViewModel}.ShowModalAsync"/>, отписка от <see cref="EditContext"/>, прочие атрибуты
/// и поведение до загрузки WebAssembly.
/// </summary>
public class JoinFormDialogTest
{
    private class FormModel
    {
        [System.ComponentModel.DataAnnotations.Required]
        public string Value { get; set; } = "";
    }

    private static BunitContext NewContext(bool interactive = true)
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        // JoinEditForm внутри диалога блокирует поля до интерактивности: без WASM форма была бы заблокирована.
        ctx.SetRendererInfo(new RendererInfo(interactive ? "WebAssembly" : "Static", isInteractive: interactive));
        return ctx;
    }

    private static IRenderedComponent<JoinFormDialog<FormModel>> RenderDialog(BunitContext ctx, FormModel model)
        => ctx.Render<JoinFormDialog<FormModel>>(p => p
            .Add(x => x.Model, model)
            .Add(x => x.FormName, "Test")
            .Add(x => x.SubmitButtonPreset, ButtonPreset.Save)
            .Add(x => x.ChildContent, builder => builder.AddMarkupContent(0, "<span>поле</span>")));

    private static bool SubmitDisabled(IRenderedComponent<JoinFormDialog<FormModel>> cut)
        => cut.FindAll(".join-dialog__footer button")[0].HasAttribute("disabled");

    /// <summary>
    /// Незаполненное обязательное поле, которого не касались: до отправки ошибки нет, клик по кнопке отправки
    /// показывает её, ставит фокус на поле и окно не закрывает; после исправления форма отправляется.
    /// </summary>
    [Fact]
    public async Task SubmitInvalid_ShowsErrorsAndStaysOpen_ThenSubmitsAfterFix()
    {
        using var ctx = NewContext();
        var module = ctx.JSInterop.SetupModule("./_content/JoinRpg.Common.WebComponents/component-interop.js");
        module.Mode = JSRuntimeMode.Loose;
        var model = new FormModel();
        var cut = ctx.Render<JoinFormDialog<FormModel>>(p => p
            .Add(x => x.Model, model)
            .Add(x => x.FormName, "Test")
            .Add(x => x.SubmitButtonPreset, ButtonPreset.Save)
            .AddChildContent<JoinTextInput>(f => f
                .Add(x => x.Value, model.Value)
                .Add(x => x.ValueChanged, v => model.Value = v ?? "")
                .Add(x => x.ValueExpression, () => model.Value)));
        var shown = cut.InvokeAsync(() => cut.Instance.ShowModalAsync());
        SubmitDisabled(cut).ShouldBeFalse();
        cut.Find("input").HasAttribute("aria-invalid").ShouldBeFalse();

        await cut.FindAll(".join-dialog__footer button")[0].ClickAsync(new MouseEventArgs());

        cut.Find("input").GetAttribute("aria-invalid").ShouldBe("true");
        module.VerifyNotInvoke("closeModal");
        _ = module.VerifyInvoke("focusFirstInvalid");
        shown.IsCompleted.ShouldBeFalse();

        cut.Find("input").Change("заполнено");
        cut.Find("input").HasAttribute("aria-invalid").ShouldBeFalse();
        await cut.FindAll(".join-dialog__footer button")[0].ClickAsync(new MouseEventArgs());

        _ = module.VerifyInvoke("closeModal");
        await cut.Find("dialog").TriggerEventAsync("onclose", EventArgs.Empty);
        (await shown).ShouldBeSameAs(model);
    }

    private class EditContextProbe : ComponentBase
    {
        [CascadingParameter]
        public EditContext? EditContext { get; set; }

        public static List<EditContext?> Seen { get; } = [];

        protected override void OnInitialized() => Seen.Add(EditContext);
    }

    /// <summary>
    /// Родитель перерисовывается на каждый ввод в поле с Immediate. Если диалог при этом пересоздаёт
    /// EditContext, EditForm пересоздаёт всё содержимое, и поле теряет фокус после каждого символа.
    /// </summary>
    [Fact]
    public void ParentRerender_KeepsEditContext()
    {
        using var ctx = NewContext();
        EditContextProbe.Seen.Clear();
        var model = new FormModel();
        RenderFragment content = builder =>
        {
            builder.OpenComponent<EditContextProbe>(0);
            builder.CloseComponent();
        };

        var cut = ctx.Render<JoinFormDialog<FormModel>>(p => p
            .Add(x => x.Model, model)
            .Add(x => x.FormName, "Test")
            .Add(x => x.SubmitButtonPreset, ButtonPreset.Save)
            .Add(x => x.ChildContent, content));

        cut.Render(p => p
            .Add(x => x.Model, model)
            .Add(x => x.FormName, "Test")
            .Add(x => x.SubmitButtonPreset, ButtonPreset.Save)
            .Add(x => x.ChildContent, content));

        // Содержимое формы создано один раз и не пересоздавалось при перерисовке
        EditContextProbe.Seen.ShouldHaveSingleItem().ShouldNotBeNull();
    }

    /// <summary>
    /// Закрытие диалога перерисовывает JoinDialog вместе с содержимым формы. Раньше форма к этому
    /// моменту уже обнуляла свой EditContext, и EditForm падал при рендере.
    /// </summary>
    [Fact]
    public async Task Submit_ClosesWithoutRenderFailure_AndReturnsModel()
    {
        using var ctx = NewContext();
        var model = new FormModel { Value = "заполнено" };
        var cut = RenderDialog(ctx, model);

        var shown = cut.InvokeAsync(() => cut.Instance.ShowModalAsync());
        await cut.FindAll(".join-dialog__footer button")[0].ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
        await cut.Find("dialog").TriggerEventAsync("onclose", EventArgs.Empty);

        (await shown).ShouldBeSameAs(model);
    }

    /// <summary>Поля диалога получают имена с префиксом FormName — браузерное автодополнение
    /// не принимает служебные поля за персональные данные.</summary>
    [Fact]
    public void ChildInput_NameIsPrefixedWithFormName()
    {
        using var ctx = NewContext();
        var model = new FormModel { Value = "заполнено" };
        var cut = ctx.Render<JoinFormDialog<FormModel>>(p => p
            .Add(x => x.Model, model)
            .Add(x => x.FormName, "Test")
            .Add(x => x.SubmitButtonPreset, ButtonPreset.Save)
            .AddChildContent<JoinTextInput>(f => f
                .Add(x => x.Value, model.Value)
                .Add(x => x.ValueChanged, _ => { })
                .Add(x => x.ValueExpression, () => model.Value)));

        cut.Find("input").GetAttribute("name").ShouldBe("Test.Value");
    }

    [Fact]
    public async Task Cancel_ReturnsNull()
    {
        using var ctx = NewContext();
        var cut = RenderDialog(ctx, new FormModel { Value = "заполнено" });

        var shown = cut.InvokeAsync(() => cut.Instance.ShowModalAsync());
        await cut.FindAll(".join-dialog__footer button").Single(b => b.TextContent.Contains("Отменить"))
            .ClickAsync(new MouseEventArgs());
        await cut.Find("dialog").TriggerEventAsync("onclose", EventArgs.Empty);

        (await shown).ShouldBeNull();
    }

    /// <summary>Esc и крестик закрывают окно без кнопки — это тоже отмена.</summary>
    [Fact]
    public async Task ClosedWithoutButton_ReturnsNull()
    {
        using var ctx = NewContext();
        var cut = RenderDialog(ctx, new FormModel { Value = "заполнено" });

        var shown = cut.InvokeAsync(() => cut.Instance.ShowModalAsync());
        await cut.Find("dialog").TriggerEventAsync("onclose", EventArgs.Empty);

        (await shown).ShouldBeNull();
    }

    /// <summary>
    /// <see cref="EditContext"/> держат дочерние компоненты формы; без отписки удалённое окно оставалось
    /// подписанным на <see cref="EditContext.OnFieldChanged"/> (стандарт 13).
    /// </summary>
    [Fact]
    public async Task Dispose_UnsubscribesFromEditContext()
    {
        using var ctx = NewContext();
        EditContextProbe.Seen.Clear();
        RenderFragment content = builder =>
        {
            builder.OpenComponent<EditContextProbe>(0);
            builder.CloseComponent();
        };
        _ = ctx.Render<JoinFormDialog<FormModel>>(p => p
            .Add(x => x.Model, new FormModel())
            .Add(x => x.FormName, "Test")
            .Add(x => x.SubmitButtonPreset, ButtonPreset.Save)
            .Add(x => x.ChildContent, content));
        var editContext = EditContextProbe.Seen.ShouldHaveSingleItem().ShouldNotBeNull();
        // На EditContext подписан и DataAnnotationsValidator — считаем только подписки самого окна
        DialogSubscribers(editContext).ShouldBe(1);

        await ctx.DisposeComponentsAsync();

        DialogSubscribers(editContext).ShouldBe(0);
    }

    private static int DialogSubscribers(EditContext editContext)
    {
        // Подписчиков события снаружи не видно — смотрим поле, в котором компилятор хранит делегат события.
        var field = typeof(EditContext).GetField(nameof(EditContext.OnFieldChanged), BindingFlags.Instance | BindingFlags.NonPublic);
        field.ShouldNotBeNull();
        var subscribers = (field.GetValue(editContext) as Delegate)?.GetInvocationList() ?? [];
        return subscribers.Count(d => d.Target is JoinFormDialog<FormModel>);
    }

    /// <summary>
    /// Атрибуты передаются в компонент JoinDialog, и Razor сопоставил бы ключ с его параметром:
    /// <c>DisableSubmit</c> или <c>Buttons</c> молча изменили бы кнопки, которые задаёт сам компонент.
    /// </summary>
    [Fact]
    public void AdditionalAttributes_JoinDialogParameter_Throws()
    {
        using var ctx = NewContext();

        _ = Should.Throw<InvalidOperationException>(() => ctx.Render<JoinFormDialog<FormModel>>(p => p
            .Add(x => x.Model, new FormModel())
            .Add(x => x.FormName, "Test")
            .Add(x => x.SubmitButtonPreset, ButtonPreset.Save)
            .Add(x => x.ChildContent, builder => builder.AddMarkupContent(0, "<span>поле</span>"))
            .AddUnmatched("DisableSubmit", false)));
    }

    [Fact]
    public void AdditionalAttributes_GoToDialog_ClassIsAppended()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<JoinFormDialog<FormModel>>(p => p
            .Add(x => x.Model, new FormModel())
            .Add(x => x.FormName, "Test")
            .Add(x => x.SubmitButtonPreset, ButtonPreset.Save)
            .Add(x => x.ChildContent, builder => builder.AddMarkupContent(0, "<span>поле</span>"))
            .AddUnmatched("id", "rename-dialog")
            .AddUnmatched("class", "my-extra"));

        var dialog = cut.Find("dialog");
        dialog.Id.ShouldBe("rename-dialog");
        dialog.ClassList.ShouldContain("join-dialog");
        dialog.ClassList.ShouldContain("join-form-dialog");
        dialog.ClassList.ShouldContain("my-extra");
    }

    /// <summary>
    /// До загрузки WebAssembly поля формы заблокированы <c>&lt;fieldset disabled&gt;</c> (ввод потерялся бы
    /// при загрузке), отправка неактивна, а открыть окно из кода нельзя.
    /// </summary>
    [Fact]
    public async Task NonInteractive_FieldsDisabled_SubmitDisabled_CannotBeShown()
    {
        using var ctx = NewContext(interactive: false);
        var cut = RenderDialog(ctx, new FormModel { Value = "заполнено" });

        cut.Find("fieldset[disabled] span").TextContent.ShouldBe("поле");
        SubmitDisabled(cut).ShouldBeTrue();
        _ = await Should.ThrowAsync<InvalidOperationException>(() => cut.InvokeAsync(() => cut.Instance.ShowModalAsync()));
    }
}
