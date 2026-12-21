namespace JoinRpg.Common.WebComponents.Test;

public class JoinMarkdownTextAreaTest
{
    [Fact]
    public void Change_IsPassedToValueChanged()
    {
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var captured = "";
        var cut = ctx.Render<JoinMarkdownTextArea>(p => p
            .Add(x => x.Value, "")
            .Add(x => x.ValueChanged, v => captured = v));

        cut.Find("textarea").Change("**текст**");

        captured.ShouldBe("**текст**");
    }

    [Fact]
    public void Placeholder_IsPassedToTextArea()
    {
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var cut = ctx.Render<JoinMarkdownTextArea>(p => p
            .Add(x => x.Value, "")
            .Add(x => x.Placeholder, "Комментарий"));

        cut.Find("textarea").GetAttribute("placeholder").ShouldBe("Комментарий");
    }

    [Fact]
    public void Counter_Shown_WhenShowCounterAndMaxLength()
    {
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var cut = ctx.Render<JoinMarkdownTextArea>(p => p
            .Add(x => x.Value, "")
            .Add(x => x.MaxLength, 3000)
            .Add(x => x.ShowCounter, true));

        cut.Find(".join-text-area__counter").TextContent.ShouldBe("0/3000");
    }

    [Fact]
    public void MaxLength_RendersMaxlengthAttribute()
    {
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var cut = ctx.Render<JoinMarkdownTextArea>(p => p
            .Add(x => x.Value, "")
            .Add(x => x.MaxLength, 3000));

        cut.Find("textarea").GetAttribute("maxlength").ShouldBe("3000");
    }

    [Fact]
    public void ReadOnlyCopyButtonAndName_ArePassedToTextArea()
    {
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var cut = ctx.Render<JoinMarkdownTextArea>(p => p
            .Add(x => x.Value, "")
            .Add(x => x.ReadOnly, true)
            .Add(x => x.HasCopyButton, true)
            .Add(x => x.CopyButtonLabel, "Скопировать описание")
            .Add(x => x.Name, "Description"));

        var textarea = cut.Find("textarea");
        textarea.HasAttribute("readonly").ShouldBeTrue();
        textarea.GetAttribute("name").ShouldBe("Description");
        cut.Find("button").GetAttribute("aria-label").ShouldBe("Скопировать описание");
    }

    [Fact]
    public void ParentChangesValue_FieldFollows()
    {
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var cut = ctx.Render<JoinMarkdownTextArea>(p => p
            .Add(x => x.Value, "черновик"));

        cut.Render(p => p.Add(x => x.Value, ""));

        cut.Find("textarea").GetAttribute("value").ShouldBe("");
    }

    [Fact]
    public void Hint_LinkOpensInNewTabWithNoopener()
    {
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var cut = ctx.Render<JoinMarkdownTextArea>(p => p
            .Add(x => x.Value, ""));

        var link = cut.Find("a[target=_blank]");
        link.GetAttribute("rel").ShouldBe("noopener");
    }

    [Fact]
    public void Hint_CanBeReplaced()
    {
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var cut = ctx.Render<JoinMarkdownTextArea>(p => p
            .Add(x => x.Value, "")
            .Add(x => x.HintContent, "Своя подсказка"));

        cut.Find(".join-description").TextContent.ShouldBe("Своя подсказка");
        cut.FindAll("a").ShouldBeEmpty();
    }

    [Fact]
    public void Hint_CanBeHidden()
    {
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var cut = ctx.Render<JoinMarkdownTextArea>(p => p
            .Add(x => x.Value, "")
            .Add(x => x.ShowHint, false));

        cut.FindAll(".join-description").ShouldBeEmpty();
    }
}
