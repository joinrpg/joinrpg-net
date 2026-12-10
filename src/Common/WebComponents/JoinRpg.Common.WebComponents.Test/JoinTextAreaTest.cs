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

        cut.FindAll(".join-textarea-counter").ShouldBeEmpty();
    }

    [Fact]
    public void Counter_NotShown_WhenOnlyShowCounter()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<JoinTextArea>(p => p
            .Add(x => x.Value, "")
            .Add(x => x.ShowCounter, true));

        cut.FindAll(".join-textarea-counter").ShouldBeEmpty();
    }

    [Fact]
    public void Counter_Shown_WhenShowCounterAndMaxLength()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<JoinTextArea>(p => p
            .Add(x => x.Value, "")
            .Add(x => x.MaxLength, 3000)
            .Add(x => x.ShowCounter, true));

        cut.Find(".join-textarea-counter").TextContent.ShouldBe("0/3000");
    }

    [Fact]
    public void Counter_StartsFromValueLength()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<JoinTextArea>(p => p
            .Add(x => x.Value, "текст")
            .Add(x => x.MaxLength, 3000)
            .Add(x => x.ShowCounter, true));

        cut.Find(".join-textarea-counter").TextContent.ShouldBe("5/3000");
    }

    [Fact]
    public void Counter_StartsFromZero_WhenValueNull()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<JoinTextArea>(p => p
            .Add(x => x.Value, null)
            .Add(x => x.MaxLength, 3000)
            .Add(x => x.ShowCounter, true));

        cut.Find(".join-textarea-counter").TextContent.ShouldBe("0/3000");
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

        cut.Find(".join-textarea-counter").TextContent.ShouldBe("6/3000");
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
        cut.Find(".join-textarea-counter").TextContent.ShouldBe("0/5000");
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
        textarea.HasAttribute("class").ShouldBeFalse();
        textarea.HasAttribute("style").ShouldBeFalse();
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
}
