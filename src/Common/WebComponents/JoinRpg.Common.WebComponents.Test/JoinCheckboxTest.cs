using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using Microsoft.AspNetCore.Components;

namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// Контракт JoinCheckbox в обычной MVC-форме: MVC биндит bool по первому значению поля в POST.
/// Проверяем, что первым уходит то, что видит пользователь, — и до загрузки WASM, и после.
/// </summary>
public class JoinCheckboxTest
{
    private const string FieldName = "Flag";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void StaticRender_PostsValue(bool value)
    {
        using var ctx = new BunitContext();
        var cut = Render(ctx, value);

        FirstPostedValue(cut.FindAll("input")).ShouldBe(value);
    }

    /// <summary>
    /// Пока WASM не загрузился, клик меняет только состояние checkbox в DOM, Blazor об этом не знает.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ClickBeforeInteractivity_PostsClickedValue(bool initial)
    {
        using var ctx = new BunitContext();
        var cut = Render(ctx, initial);
        var inputs = cut.FindAll("input");

        var checkbox = inputs.OfType<IHtmlInputElement>().Single(i => i.Type == "checkbox");
        checkbox.IsChecked = !initial;

        FirstPostedValue(inputs).ShouldBe(!initial);
    }

    [Fact]
    public void Interactive_ChangePostsNewValueAndNotifies()
    {
        using var ctx = new BunitContext();
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        var changes = new List<bool>();
        var cut = Render(ctx, true, changes.Add);

        cut.Find("input[type=checkbox]").Change(false);
        FirstPostedValue(cut.FindAll("input")).ShouldBe(false);

        cut.Find("input[type=checkbox]").Change(true);
        FirstPostedValue(cut.FindAll("input")).ShouldBe(true);

        changes.ShouldBe([false, true]);
    }

    /// <summary>
    /// Отключённый checkbox браузер не постит — значение должно дойти до сервера неизменным.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Disabled_PostsCurrentValue(bool value)
    {
        using var ctx = new BunitContext();
        var cut = Render(ctx, value, disabled: true);

        FirstPostedValue(cut.FindAll("input")).ShouldBe(value);
    }

    [Fact]
    public void Disabled_RendersDisabledCheckbox()
    {
        using var ctx = new BunitContext();
        var cut = Render(ctx, true, disabled: true);

        cut.Find("input[type=checkbox]").HasAttribute("disabled").ShouldBeTrue();
    }

    private sealed class RequiredModel
    {
        [BooleanRequired]
        public bool Agreed { get; set; }

        [System.ComponentModel.DataAnnotations.Required]
        public bool PlainRequired { get; set; }
    }

    /// <summary>[BooleanRequired] — галочку надо отметить: диктор слышит «обязательно».</summary>
    [Fact]
    public void BooleanRequiredOnModel_RendersAriaRequired()
    {
        using var ctx = new BunitContext();
        var model = new RequiredModel();
        var cut = ctx.Render<JoinCheckbox>(p => p
            .Add(x => x.Value, model.Agreed)
            .Add(x => x.ValueExpression, () => model.Agreed));

        cut.Find("input[type=checkbox]").GetAttribute("aria-required").ShouldBe("true");
    }

    /// <summary>Обычный [Required] на bool выполнен всегда — галочка не обязательна.</summary>
    [Fact]
    public void PlainRequiredOnBool_NoAriaRequired()
    {
        using var ctx = new BunitContext();
        var model = new RequiredModel();
        var cut = ctx.Render<JoinCheckbox>(p => p
            .Add(x => x.Value, model.PlainRequired)
            .Add(x => x.ValueExpression, () => model.PlainRequired));

        cut.Find("input[type=checkbox]").HasAttribute("aria-required").ShouldBeFalse();
    }

    [Fact]
    public void RequiredParameter_RendersAriaRequired()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinCheckbox>(p => p
            .Add(x => x.Value, false)
            .Add(x => x.Required, true));

        cut.Find("input[type=checkbox]").GetAttribute("aria-required").ShouldBe("true");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DisabledFalse_BehavesAsEnabled(bool initial)
    {
        using var ctx = new BunitContext();
        var cut = Render(ctx, initial, disabled: false);
        var inputs = cut.FindAll("input");

        var checkbox = inputs.OfType<IHtmlInputElement>().Single(i => i.Type == "checkbox");
        checkbox.IsChecked = !initial;

        FirstPostedValue(inputs).ShouldBe(!initial);
    }

    private sealed class Model
    {
        public bool Flag { get; set; }
    }

    /// <summary>Внутри JoinEditForm (область InputNameScope) оба input получают имя с префиксом FormName.</summary>
    [Fact]
    public void NameScope_BothInputsPrefixed()
    {
        using var ctx = new BunitContext();
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        var model = new ScopeModel();
        var cut = ctx.Render<JoinEditForm>(p => p
            .Add(x => x.FormName, "EditPaymentType")
            .Add(x => x.EditContext, new Microsoft.AspNetCore.Components.Forms.EditContext(model))
            .AddChildContent<JoinCheckbox>(f => f
                .Add(x => x.Value, model.IsDefault)
                .Add(x => x.ValueChanged, _ => { })
                .Add(x => x.ValueExpression, () => model.IsDefault)));

        cut.Find("input[type=checkbox]").GetAttribute("name").ShouldBe("EditPaymentType.IsDefault");
        cut.Find("input[type=hidden]").GetAttribute("name").ShouldBe("EditPaymentType.IsDefault");
    }

    /// <summary>Явный Name побеждает и имя из ValueExpression, и префикс формы.</summary>
    [Fact]
    public void ExplicitName_WinsOverExpressionAndScope()
    {
        using var ctx = new BunitContext();
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        var model = new ScopeModel();
        var cut = ctx.Render<JoinEditForm>(p => p
            .Add(x => x.FormName, "EditPaymentType")
            .Add(x => x.EditContext, new Microsoft.AspNetCore.Components.Forms.EditContext(model))
            .AddChildContent<JoinCheckbox>(f => f
                .Add(x => x.Value, model.IsDefault)
                .Add(x => x.ValueExpression, () => model.IsDefault)
                .Add(x => x.Name, "Custom.Name")));

        cut.Find("input[type=checkbox]").GetAttribute("name").ShouldBe("Custom.Name");
        cut.Find("input[type=hidden]").GetAttribute("name").ShouldBe("Custom.Name");
    }

    private sealed class ScopeModel
    {
        public bool IsDefault { get; set; }
    }

    /// <summary>
    /// Родитель сам поменял привязанное значение («отметить все», сброс формы) — галочка и скрытое поле
    /// отключённой галочки показывают новое значение (#6532).
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ValueChangedByParent_IsReflected(bool disabled)
    {
        using var ctx = new BunitContext();
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        var cut = Render(ctx, false, disabled: disabled);

        cut.Render(p => p.Add(x => x.Value, true));

        cut.Find("input[type=checkbox]").HasAttribute("checked").ShouldBeTrue();
        FirstPostedValue(cut.FindAll("input")).ShouldBe(true);

        cut.Render(p => p.Add(x => x.Value, false));

        cut.Find("input[type=checkbox]").HasAttribute("checked").ShouldBeFalse();
        FirstPostedValue(cut.FindAll("input")).ShouldBe(false);
    }

    /// <summary>Клик, затем родитель перерисовался с тем же новым значением — галочка остаётся отмеченной.</summary>
    [Fact]
    public void Click_ThenParentRerendersWithNewValue_StaysChecked()
    {
        using var ctx = new BunitContext();
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        var cut = Render(ctx, false);

        cut.Find("input[type=checkbox]").Change(true);
        cut.Render(p => p.Add(x => x.Value, true));

        cut.Find("input[type=checkbox]").HasAttribute("checked").ShouldBeTrue();
        FirstPostedValue(cut.FindAll("input")).ShouldBe(true);
    }

    /// <summary>
    /// Односторонний Value без обработки ValueChanged (галочка в форме, которая постится целиком):
    /// перерисовка родителя с прежним значением не сбрасывает выбор пользователя.
    /// </summary>
    [Fact]
    public void Click_ThenParentRerendersWithOldValue_KeepsUserChoice()
    {
        using var ctx = new BunitContext();
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        var cut = Render(ctx, false);

        cut.Find("input[type=checkbox]").Change(true);
        cut.Render(p => p.Add(x => x.Value, false));

        cut.Find("input[type=checkbox]").HasAttribute("checked").ShouldBeTrue();
    }

    /// <summary>Без ValueExpression (только Value + ValueChanged) компонент рендерится и меняет значение.</summary>
    [Fact]
    public void WithoutValueExpression_Works()
    {
        using var ctx = new BunitContext();
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        var changes = new List<bool>();
        var cut = ctx.Render<JoinEditForm>(p => p
            .Add(x => x.EditContext, new Microsoft.AspNetCore.Components.Forms.EditContext(new Model()))
            .AddChildContent<JoinCheckbox>(f => f
                .Add(x => x.Value, false)
                .Add(x => x.ValueChanged, v => changes.Add(v))));

        cut.Find("input[type=checkbox]").Change(true);

        changes.ShouldBe([true]);
        cut.Find("input[type=checkbox]").HasAttribute("name").ShouldBeFalse();
    }

    [Fact]
    public void PassedClass_IsAppendedToOwnClass()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinCheckbox>(p => p
            .Add(x => x.Value, false)
            .AddUnmatched("class", "extra"));

        cut.Find("input[type=checkbox]").ClassList.ShouldBe(["join-checkbox", "extra"], ignoreOrder: true);
    }

    private static IRenderedComponent<JoinCheckbox> Render(BunitContext ctx, bool value, Action<bool>? onChange = null, bool? disabled = null)
    {
        var model = new Model { Flag = value };
        return ctx.Render<JoinCheckbox>(p =>
        {
            _ = p
                .Add(x => x.Value, model.Flag)
                .Add(x => x.ValueExpression, () => model.Flag)
                .Add(x => x.ValueChanged, v => onChange?.Invoke(v));
            if (disabled is bool d)
            {
                _ = p.Add(x => x.Disabled, d);
            }
        });
    }

    /// <summary>
    /// Значения поля в порядке документа так, как их отправит браузер: hidden всегда,
    /// checkbox — только отмеченный и не отключённый. MVC берёт первое.
    /// </summary>
    private static bool FirstPostedValue(IEnumerable<IElement> inputs)
    {
        var posted = inputs
            .OfType<IHtmlInputElement>()
            .Where(i => i.Name == FieldName)
            .Where(i => i.Type != "checkbox" || (i.IsChecked && !i.IsDisabled))
            .Select(i => i.Value)
            .ToList();

        posted.ShouldNotBeEmpty();
        return bool.Parse(posted[0]);
    }
}
