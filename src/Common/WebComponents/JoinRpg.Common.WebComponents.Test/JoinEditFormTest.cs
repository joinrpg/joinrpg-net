using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;

namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// Обёртка формы: до интерактивности форма видна, но заблокирована <c>&lt;fieldset disabled&gt;</c>
/// (иначе форма с префиксными именами полей постилась бы нативно и ломала бы биндинг, а ввод стёрся бы
/// при загрузке WebAssembly), в интерактивном рендере поля получают имена с префиксом FormName,
/// обработчики EditForm пробрасываются. Режим Static (для статических SSR-страниц): форма не
/// блокируется, имена полей — полный путь привязки, method="post" принудительно.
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
    public void StaticMode_NonInteractiveRender_RendersFormNotDisabled()
    {
        using var ctx = NewContext(interactive: false);
        var cut = ctx.Render<JoinEditForm>(p => p
            .Add(x => x.FormName, "login")
            .Add(x => x.Static, true)
            .Add(x => x.EditContext, new EditContext(new FormModel()))
            .AddChildContent("<p>форма</p>"));

        cut.Markup.ShouldContain("<form");
        cut.Markup.ShouldContain("форма");
        cut.FindAll("fieldset[disabled]").ShouldBeEmpty();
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
            .AddChildContent<JoinCheckbox>(f => f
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

    /// <summary>Модель с обязательным полем — для проверки сообщений валидации.</summary>
    private class RequiredModel
    {
        [Required(ErrorMessage = "Заполните имя")]
        public string Name { get; set; } = "";
    }

    /// <summary>
    /// Родитель формы, как у потребителя: JoinEditForm с Model= и колбэком отправки, после которого
    /// родитель перерисовывается (EventCallback с получателем — самим родителем).
    /// </summary>
    private sealed class InvalidSubmitHost : ComponentBase
    {
        private readonly RequiredModel model = new();

        public int InvalidCount { get; private set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<JoinEditForm>(0);
            builder.AddComponentParameter(1, nameof(JoinEditForm.FormName), "C");
            builder.AddComponentParameter(2, nameof(JoinEditForm.Model), model);
            builder.AddComponentParameter(3, nameof(JoinEditForm.OnInvalidSubmit),
                EventCallback.Factory.Create<EditContext>(this, () => InvalidCount++));
            builder.AddComponentParameter(4, nameof(JoinEditForm.ChildContent), (RenderFragment)(b =>
            {
                b.OpenComponent<DataAnnotationsValidator>(0);
                b.CloseComponent();
                b.OpenComponent<ValidationMessage<string>>(1);
                b.AddComponentParameter(2, nameof(ValidationMessage<string>.For), (Expression<Func<string>>)(() => model.Name));
                b.CloseComponent();
            }));
            builder.CloseComponent();
        }
    }

    /// <summary>
    /// #6397: с Model= и OnInvalidSubmit сообщения валидации не показывались. Родитель перерисовывался после
    /// колбэка, JoinEditForm передавал EditForm явный EditContext=null — и EditForm заводил новый EditContext,
    /// а сообщения оставались в старом.
    /// </summary>
    [Fact]
    public void ModelAndOnInvalidSubmit_ParentRerender_KeepsValidationMessages()
    {
        using var ctx = NewContext(interactive: true);
        var cut = ctx.Render<InvalidSubmitHost>();

        cut.Find("form").Submit();

        cut.Instance.InvalidCount.ShouldBe(1);
        cut.Find(".validation-message").TextContent.ShouldBe("Заполните имя");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AdditionalAttributes_ReachForm(bool staticMode)
    {
        using var ctx = NewContext(interactive: true);
        var cut = ctx.Render<JoinEditForm>(p => p
            .Add(x => x.FormName, "Test")
            .Add(x => x.Static, staticMode)
            .Add(x => x.EditContext, new EditContext(new FormModel()))
            .AddUnmatched("class", "my-form")
            .AddUnmatched("id", "my-form-id")
            .AddUnmatched("autocomplete", "off")
            .AddChildContent("<p>форма</p>"));

        var form = cut.Find("form");
        form.GetAttribute("class").ShouldBe("my-form");
        form.GetAttribute("id").ShouldBe("my-form-id");
        form.GetAttribute("autocomplete").ShouldBe("off");
    }

    [Fact]
    public void FormNameChange_ChangesFieldNamePrefix()
    {
        using var ctx = NewContext(interactive: true);
        var model = new FormModel();
        var cut = ctx.Render<JoinEditForm>(p => p
            .Add(x => x.FormName, "First")
            .Add(x => x.EditContext, new EditContext(model))
            .AddChildContent<JoinTextInput>(f => f
                .Add(x => x.Value, model.Name)
                .Add(x => x.ValueChanged, _ => { })
                .Add(x => x.ValueExpression, () => model.Name)));

        cut.Render(p => p.Add(x => x.FormName, "Second"));

        cut.Find("input").GetAttribute("name").ShouldBe("Second.Name");
    }

    /// <summary>#6528: до загрузки WebAssembly форма видна, но заблокирована — ни ввода, ни нативной отправки.</summary>
    [Fact]
    public void NonInteractiveRender_ShowsFormInsideDisabledFieldset()
    {
        using var ctx = NewContext(interactive: false);
        var cut = ctx.Render<JoinEditForm>(p => p
            .Add(x => x.FormName, "Test")
            .Add(x => x.EditContext, new EditContext(new FormModel()))
            .AddChildContent("<p class=\"content\">форма</p>"));

        cut.Find("form fieldset[disabled] .content").TextContent.ShouldBe("форма");
    }

    /// <summary>
    /// Плашка объясняет, почему форма не отвечает. Она вне fieldset и есть, только пока форма заблокирована.
    /// </summary>
    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void LoadingMessage_ShownOnlyWhileFormBlocked(bool interactive, bool staticMode, bool shown)
    {
        using var ctx = NewContext(interactive);
        var cut = ctx.Render<JoinEditForm>(p => p
            .Add(x => x.FormName, "Test")
            .Add(x => x.Static, staticMode)
            .Add(x => x.LoadingMessage, "Ждём")
            .Add(x => x.EditContext, new EditContext(new FormModel()))
            .AddChildContent("<p>форма</p>"));

        cut.FindAll("[role=status]").Select(x => x.TextContent).ShouldBe(shown ? ["Ждём"] : []);
        cut.FindAll("fieldset [role=status]").ShouldBeEmpty();
    }

    [Fact]
    public void InteractiveRender_FieldsetEnabled()
    {
        using var ctx = NewContext(interactive: true);
        var cut = ctx.Render<JoinEditForm>(p => p
            .Add(x => x.FormName, "Test")
            .Add(x => x.EditContext, new EditContext(new FormModel()))
            .AddChildContent("<p class=\"content\">форма</p>"));

        cut.Find("form fieldset .content").TextContent.ShouldBe("форма");
        cut.FindAll("fieldset[disabled]").ShouldBeEmpty();
    }

    /// <summary>Префиксные имена до интерактивности безопасны: поля в отключённом fieldset браузер не постит.</summary>
    [Fact]
    public void NonInteractiveRender_FieldNamePrefixedWithFormName()
    {
        using var ctx = NewContext(interactive: false);
        var model = new FormModel();
        var cut = ctx.Render<JoinEditForm>(p => p
            .Add(x => x.FormName, "Test")
            .Add(x => x.EditContext, new EditContext(model))
            .AddChildContent<JoinTextInput>(f => f
                .Add(x => x.Value, model.Name)
                .Add(x => x.ValueChanged, _ => { })
                .Add(x => x.ValueExpression, () => model.Name)));

        cut.Find("fieldset[disabled] input").GetAttribute("name").ShouldBe("Test.Name");
    }

    [Fact]
    public void StaticMode_InteractiveRender_RendersForm()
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
