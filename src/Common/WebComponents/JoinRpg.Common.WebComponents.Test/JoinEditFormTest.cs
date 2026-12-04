using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// Обёртка формы: в статическом рендере содержимое не рендерится вовсе (иначе форма с
/// префиксными именами полей постилась бы нативно и ломала бы биндинг), в интерактивном —
/// поля получают имена с префиксом FormName, обработчики EditForm пробрасываются.
/// Режим Static (для статических SSR-страниц): форма рендерится без гейта, имена полей — полный
/// путь привязки, method="post" принудительно.
/// </summary>
public class JoinEditFormTest
{
    private class FormModel
    {
        public string Name { get; set; } = "";
        public bool Flag { get; set; }
    }

    private static BunitContext NewContext(bool interactive)
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: interactive));
        return ctx;
    }

    [Fact]
    public void StaticRender_ShowsLoadingInsteadOfForm()
    {
        using var ctx = NewContext(interactive: false);
        var cut = ctx.Render<JoinEditForm>(p => p
            .Add(x => x.FormName, "Test")
            .Add(x => x.EditContext, new EditContext(new FormModel()))
            .AddChildContent("<p>секретная форма</p>"));

        cut.Markup.ShouldNotContain("<form");
        cut.Markup.ShouldNotContain("секретная форма");
        cut.Markup.ShouldContain("Идет загрузка");
    }

    [Fact]
    public void InteractiveRender_ChildInputNamePrefixedWithFormName()
    {
        using var ctx = NewContext(interactive: true);
        var model = new FormModel();
        var cut = ctx.Render<JoinEditForm>(p => p
            .Add(x => x.FormName, "AddPaymentType")
            .Add(x => x.EditContext, new EditContext(model))
            .AddChildContent<JoinTextInput>(f => f
                .Add(x => x.Value, model.Name)
                .Add(x => x.ValueChanged, _ => { })
                .Add(x => x.ValueExpression, () => model.Name)));

        cut.Find("input").GetAttribute("name").ShouldBe("AddPaymentType.Name");
    }

    [Fact]
    public void OnValidSubmit_PassedThrough()
    {
        using var ctx = NewContext(interactive: true);
        var submitted = false;
        var cut = ctx.Render<JoinEditForm>(p => p
            .Add(x => x.FormName, "Test")
            .Add(x => x.EditContext, new EditContext(new FormModel()))
            .Add(x => x.OnValidSubmit, () => { submitted = true; })
            .AddChildContent("<button type=\"submit\">Сохранить</button>"));

        cut.Find("form").Submit();

        submitted.ShouldBeTrue();
    }

    [Fact]
    public void OnSubmit_PassedThrough()
    {
        using var ctx = NewContext(interactive: true);
        var submitted = false;
        var cut = ctx.Render<JoinEditForm>(p => p
            .Add(x => x.FormName, "Test")
            .Add(x => x.EditContext, new EditContext(new FormModel()))
            .Add(x => x.OnSubmit, () => { submitted = true; })
            .AddChildContent("<button type=\"submit\">Сохранить</button>"));

        cut.Find("form").Submit();

        submitted.ShouldBeTrue();
    }

    [Fact]
    public void StaticMode_NonInteractiveRender_RendersFormWithoutGate()
    {
        using var ctx = NewContext(interactive: false);
        var cut = ctx.Render<JoinEditForm>(p => p
            .Add(x => x.FormName, "login")
            .Add(x => x.Static, true)
            .Add(x => x.EditContext, new EditContext(new FormModel()))
            .AddChildContent("<p>форма</p>"));

        cut.Markup.ShouldContain("<form");
        cut.Markup.ShouldContain("форма");
        cut.Markup.ShouldNotContain("Идет загрузка");
    }

    /// <summary>Модель как у страницы: свойство компонента под [SupplyParameterFromForm].</summary>
    private FormModel Input { get; } = new();

    /// <summary>
    /// Имя поля — полный путь привязки, как у InputText: [SupplyParameterFromForm] Input биндит
    /// только Input.Name, голое Name не свяжется (так сломался вход в IdPortal после #6340).
    /// </summary>
    [Fact]
    public void StaticMode_TextInputNameIsBindingPath()
    {
        using var ctx = NewContext(interactive: false);
        var cut = ctx.Render<JoinEditForm>(p => p
            .Add(x => x.FormName, "login")
            .Add(x => x.Static, true)
            .Add(x => x.EditContext, new EditContext(Input))
            .AddChildContent<JoinTextInput>(f => f
                .Add(x => x.Value, Input.Name)
                .Add(x => x.ValueChanged, _ => { })
                .Add(x => x.ValueExpression, () => Input.Name)));

        cut.Find("input").GetAttribute("name").ShouldBe("Input.Name");
    }

    [Fact]
    public void StaticMode_CheckboxNameIsBindingPath()
    {
        using var ctx = NewContext(interactive: false);
        var cut = ctx.Render<JoinEditForm>(p => p
            .Add(x => x.FormName, "login")
            .Add(x => x.Static, true)
            .Add(x => x.EditContext, new EditContext(Input))
            .AddChildContent<CheckboxInput>(f => f
                .Add(x => x.Value, Input.Flag)
                .Add(x => x.ValueChanged, _ => { })
                .Add(x => x.ValueExpression, () => Input.Flag)));

        cut.Find("input[type=checkbox]").GetAttribute("name").ShouldBe("Input.Flag");
        cut.Find("input[type=hidden]").GetAttribute("name").ShouldBe("Input.Flag");
    }

    [Fact]
    public void StaticMode_ExplicitNameWins()
    {
        using var ctx = NewContext(interactive: false);
        var cut = ctx.Render<JoinEditForm>(p => p
            .Add(x => x.FormName, "login")
            .Add(x => x.Static, true)
            .Add(x => x.EditContext, new EditContext(Input))
            .AddChildContent<JoinTextInput>(f => f
                .Add(x => x.Value, "")
                .Add(x => x.Name, "Input.ProviderName")));

        cut.Find("input").GetAttribute("name").ShouldBe("Input.ProviderName");
    }

    [Fact]
    public void StaticMode_MethodPostForcedEvenWhenCallerPassesGet()
    {
        using var ctx = NewContext(interactive: false);
        var cut = ctx.Render<JoinEditForm>(p => p
            .Add(x => x.FormName, "login")
            .Add(x => x.Static, true)
            .Add(x => x.EditContext, new EditContext(new FormModel()))
            .AddUnmatched("method", "get")
            .AddChildContent("<p>форма</p>"));

        cut.Find("form").GetAttribute("method").ShouldBe("post");
    }

    [Fact]
    public void StaticMode_InteractiveRender_RendersWithoutGate()
    {
        using var ctx = NewContext(interactive: true);
        var cut = ctx.Render<JoinEditForm>(p => p
            .Add(x => x.FormName, "login")
            .Add(x => x.Static, true)
            .Add(x => x.EditContext, new EditContext(new FormModel()))
            .AddChildContent("<p>форма</p>"));

        cut.Markup.ShouldContain("<form");
        cut.Markup.ShouldContain("форма");
    }
}
