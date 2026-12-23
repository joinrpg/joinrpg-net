using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;

namespace JoinRpg.Common.WebComponents.Test;

public class JoinTextAreaTest
{
    private static BunitContext NewContext()
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        return ctx;
    }

    [Fact]
    public void Counter_NotShown_WhenOnlyMaxLength()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<JoinTextArea>(p => p
            .Add(x => x.Value, "")
            .Add(x => x.MaxLength, 3000));

        cut.FindAll(".join-text-area__counter").ShouldBeEmpty();
    }

    [Fact]
    public void Counter_NotShown_WhenOnlyShowCounter()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<JoinTextArea>(p => p
            .Add(x => x.Value, "")
            .Add(x => x.ShowCounter, true));

        cut.FindAll(".join-text-area__counter").ShouldBeEmpty();
    }

    [Fact]
    public void Counter_Shown_WhenShowCounterAndMaxLength()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<JoinTextArea>(p => p
            .Add(x => x.Value, "")
            .Add(x => x.MaxLength, 3000)
            .Add(x => x.ShowCounter, true));

        cut.Find(".join-text-area__counter").TextContent.ShouldBe("0/3000");
    }

    [Fact]
    public void Counter_StartsFromValueLength()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<JoinTextArea>(p => p
            .Add(x => x.Value, "текст")
            .Add(x => x.MaxLength, 3000)
            .Add(x => x.ShowCounter, true));

        cut.Find(".join-text-area__counter").TextContent.ShouldBe("5/3000");
    }

    [Fact]
    public void Counter_StartsFromZero_WhenValueNull()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<JoinTextArea>(p => p
            .Add(x => x.Value, null)
            .Add(x => x.MaxLength, 3000)
            .Add(x => x.ShowCounter, true));

        cut.Find(".join-text-area__counter").TextContent.ShouldBe("0/3000");
    }

    [Fact]
    public void Counter_UpdatesOnInput()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<JoinTextArea>(p => p
            .Add(x => x.Value, "")
            .Add(x => x.MaxLength, 3000)
            .Add(x => x.ShowCounter, true));

        cut.Find("textarea").Input("привет");

        cut.Find(".join-text-area__counter").TextContent.ShouldBe("6/3000");
    }

    [Fact]
    public void MaxLength_RendersMaxlengthAttribute()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<JoinTextArea>(p => p
            .Add(x => x.Value, "")
            .Add(x => x.MaxLength, 3000));

        cut.Find("textarea").GetAttribute("maxlength").ShouldBe("3000");
    }

    [Fact]
    public void MaxLength_NotSet_MaxlengthAttributeAbsent()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<JoinTextArea>(p => p
            .Add(x => x.Value, ""));

        cut.Find("textarea").GetAttribute("maxlength").ShouldBeNull();
    }

    [Fact]
    public void MaxLength_LowercaseAttribute_BindsToParameterInSync()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<JoinTextArea>(p => p
            .Add(x => x.Value, "")
            .Add(x => x.MaxLength, 3000)
            .Add(x => x.ShowCounter, true)
            .AddUnmatched("maxlength", 5000));

        cut.Find("textarea").GetAttribute("maxlength").ShouldBe("5000");
        cut.Find(".join-text-area__counter").TextContent.ShouldBe("0/5000");
    }

    /// <summary>
    /// Оформление поля — в scoped CSS компонента, опора на Bootstrap (class="form-control")
    /// запрещена: без Bootstrap CSS поле должно выглядеть так же.
    /// </summary>
    [Fact]
    public void TextArea_DoesNotUseBootstrapFormControlClass()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<JoinTextArea>(p => p
            .Add(x => x.Value, ""));

        var textarea = cut.Find("textarea");
        textarea.ClassList.ShouldBe(["join-input", "join-text-area__control"], ignoreOrder: true);
        textarea.HasAttribute("style").ShouldBeFalse();
    }

    /// <summary>
    /// При field-sizing: content атрибут rows на высоту не влияет: минимальную высоту задаёт CSS
    /// по переменной --join-text-area-rows. Она на обёртке, поэтому style потребителя на textarea её не стирает.
    /// </summary>
    [Fact]
    public void Rows_ReachesMinHeightVariable_EvenWithConsumerStyle()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<JoinTextArea>(p => p
            .Add(x => x.Value, "")
            .Add(x => x.Rows, 7)
            .AddUnmatched("style", "color: red"));

        cut.Find(".join-text-area").GetAttribute("style")!.ShouldContain("--join-text-area-rows: 7");
        var textarea = cut.Find("textarea");
        textarea.GetAttribute("rows").ShouldBe("7");
        textarea.GetAttribute("style").ShouldBe("color: red");
    }

    private class ScopeModel
    {
        public string Name { get; set; } = "";
    }

    /// <summary>Внутри JoinEditForm (область InputNameScope) производное имя поля получает префикс FormName.</summary>
    [Fact]
    public void NameScope_RendersPrefixedName()
    {
        using var ctx = NewContext();
        ctx.SetRendererInfo(new Microsoft.AspNetCore.Components.RendererInfo("WebAssembly", isInteractive: true));
        var model = new ScopeModel();
        var cut = ctx.Render<JoinEditForm>(p => p
            .Add(x => x.FormName, "AddPaymentType")
            .Add(x => x.EditContext, new Microsoft.AspNetCore.Components.Forms.EditContext(model))
            .AddChildContent<JoinTextArea>(f => f
                .Add(x => x.Value, model.Name)
                .Add(x => x.ValueChanged, _ => { })
                .Add(x => x.ValueExpression, () => model.Name)));

        cut.Find("textarea").GetAttribute("name").ShouldBe("AddPaymentType.Name");
    }

    /// <summary>Явный Name побеждает производное имя из ValueExpression и области имён формы.</summary>
    [Fact]
    public void ExplicitName_WinsOverNameScope()
    {
        using var ctx = NewContext();
        ctx.SetRendererInfo(new Microsoft.AspNetCore.Components.RendererInfo("WebAssembly", isInteractive: true));
        var model = new ScopeModel();
        var cut = ctx.Render<JoinEditForm>(p => p
            .Add(x => x.FormName, "AddPaymentType")
            .Add(x => x.EditContext, new Microsoft.AspNetCore.Components.Forms.EditContext(model))
            .AddChildContent<JoinTextArea>(f => f
                .Add(x => x.Value, model.Name)
                .Add(x => x.ValueChanged, _ => { })
                .Add(x => x.ValueExpression, () => model.Name)
                .Add(x => x.Name, "Description")));

        cut.Find("textarea").GetAttribute("name").ShouldBe("Description");
    }

    /// <summary>Родитель поменял Value после первого рендера (очистка, подстановка шаблона) — поле и счётчик показывают новое.</summary>
    [Fact]
    public void ParentChangesValue_FieldAndCounterFollow()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<JoinTextArea>(p => p
            .Add(x => x.Value, "a")
            .Add(x => x.MaxLength, 10)
            .Add(x => x.ShowCounter, true));

        cut.Render(p => p.Add(x => x.Value, "bcd"));

        cut.Find("textarea").GetAttribute("value").ShouldBe("bcd");
        cut.Find(".join-text-area__counter").TextContent.ShouldBe("3/10");
    }

    /// <summary>Пользователь ввёл текст, родитель (@bind) перерисовался с набранным значением — текст остаётся.</summary>
    [Fact]
    public void Change_ThenParentRerendersWithTypedValue_KeepsText()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<JoinTextArea>(p => p
            .Add(x => x.Value, "")
            .Add(x => x.ValueChanged, _ => { }));

        cut.Find("textarea").Change("x");
        cut.Render(p => p.Add(x => x.Value, "x"));

        cut.Find("textarea").GetAttribute("value").ShouldBe("x");
    }

    /// <summary>
    /// Односторонний Value без обработки ValueChanged (поле формы, которая постится целиком):
    /// перерисовка родителя с прежним значением набранный текст не стирает.
    /// </summary>
    [Fact]
    public void Change_ThenParentRerendersWithOldValue_KeepsUserText()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<JoinTextArea>(p => p
            .Add(x => x.Value, ""));

        cut.Find("textarea").Change("набранный текст");
        cut.Render(p => p.Add(x => x.Value, ""));

        cut.Find("textarea").GetAttribute("value").ShouldBe("набранный текст");
    }

    /// <summary>
    /// Статический рендер (MVC/SSR-форма без интерактивности): текст выводится содержимым тега,
    /// иначе поле придёт пустым и форма запостит пустое значение.
    /// </summary>
    [Fact]
    public async Task StaticRender_WritesValueAsTagContent()
    {
        await using var serviceProvider = new ServiceCollection()
            .AddSingleton<IJSRuntime, NoJsRuntime>()
            .BuildServiceProvider();
        await using var renderer = new HtmlRenderer(serviceProvider, NullLoggerFactory.Instance);

        var html = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var output = await renderer.RenderComponentAsync<JoinTextArea>(
                ParameterView.FromDictionary(new Dictionary<string, object?>
                {
                    // Латиница: HtmlRenderer кодирует кириллицу в &#x…;, сравнивать неудобно.
                    [nameof(JoinTextArea.Value)] = "line <1>",
                    [nameof(JoinTextArea.Name)] = "Text",
                }));
            return output.ToHtmlString();
        });

        html.ShouldContain(">line &lt;1&gt;</textarea>");
        html.ShouldNotContain("value=");
    }

    private sealed class NoJsRuntime : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
            => throw new NotSupportedException();

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
            => throw new NotSupportedException();
    }

    /// <summary>Кнопка копирования из одной иконки: имя для экранного диктора — aria-label, подсказка — JoinTooltip, не title.</summary>
    [Fact]
    public void CopyButton_HasAccessibleNameWithoutTitle()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<JoinTextArea>(p => p
            .Add(x => x.Value, "секрет")
            .Add(x => x.HasCopyButton, true));

        var button = cut.Find("button");
        button.GetAttribute("aria-label").ShouldBe("Скопировать");
        button.HasAttribute("title").ShouldBeFalse();
        cut.Find("[role=tooltip]").TextContent.Trim().ShouldBe("Скопировать");
    }

    [Fact]
    public void CopyButtonLabel_IsOverridable()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<JoinTextArea>(p => p
            .Add(x => x.Value, "секрет")
            .Add(x => x.HasCopyButton, true)
            .Add(x => x.CopyButtonLabel, "Скопировать ключ"));

        cut.Find("button").GetAttribute("aria-label").ShouldBe("Скопировать ключ");
    }

    /// <summary>Кнопка копирует текущий текст поля, в том числе изменённый родителем.</summary>
    [Fact]
    public void CopyButton_CopiesCurrentText()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<JoinTextArea>(p => p
            .Add(x => x.Value, "старый")
            .Add(x => x.HasCopyButton, true));
        cut.Render(p => p.Add(x => x.Value, "новый"));

        cut.Find("button").Click();

        ctx.JSInterop.VerifyInvoke("navigator.clipboard.writeText").Arguments.ShouldBe(["новый"]);
    }
}
