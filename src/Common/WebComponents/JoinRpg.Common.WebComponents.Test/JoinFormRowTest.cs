using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Components;

namespace JoinRpg.Common.WebComponents.Test;

/// <summary>Контракт строки формы <see cref="JoinFormRow"/> и <see cref="JoinFormRowFor{T}"/>.</summary>
public class JoinFormRowTest
{
    [Fact]
    public void Description_RendersUnderField()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinFormRow>(p => p
            .Add(x => x.Label, "Подпись")
            .Add(x => x.Description, "Пояснение"));

        cut.Find(".join-form-row__field .join-description").TextContent.ShouldBe("Пояснение");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void WithoutDescription_NoEmptyDescription(string? description)
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinFormRow>(p => p
            .Add(x => x.Label, "Подпись")
            .Add(x => x.Description, description));

        cut.FindAll(".join-description").ShouldBeEmpty();
    }

    /// <summary>
    /// Прочие атрибуты доходят до корня строки, а переданный class дописывается к join-form-row:
    /// без него строка теряет раскладку и отступы. hidden на корне прячет строку (см. JoinFormRow.razor.css).
    /// </summary>
    [Fact]
    public void AdditionalAttributes_GoToRoot_ClassIsAppended()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinFormRow>(p => p
            .Add(x => x.Label, "Подпись")
            .AddUnmatched("id", "row")
            .AddUnmatched("hidden", true)
            .AddUnmatched("data-test", "x")
            .AddUnmatched("class", "extra"));

        var root = cut.Find("#row");
        root.HasAttribute("hidden").ShouldBeTrue();
        root.GetAttribute("data-test").ShouldBe("x");
        root.ClassList.ShouldBe(["join-form-row", "extra"], ignoreOrder: true);
    }

    [Fact]
    public void FormRowFor_AdditionalAttributes_GoToRoot_ClassIsAppended()
    {
        using var ctx = new BunitContext();
        var model = new Model();
        var cut = ctx.Render<JoinFormRowFor<string>>(p => p
            .Add(x => x.For, () => model.Text)
            .AddUnmatched("id", "row")
            .AddUnmatched("hidden", true)
            .AddUnmatched("class", "extra"));

        var root = cut.Find("#row");
        root.HasAttribute("hidden").ShouldBeTrue();
        root.ClassList.ShouldBe(["join-form-row", "extra"], ignoreOrder: true);
    }

    [Fact]
    public void FormRowFor_LabelAndDescriptionFromDisplay()
    {
        using var ctx = new BunitContext();
        var model = new Model();
        var cut = ctx.Render<JoinFormRowFor<string>>(p => p
            .Add(x => x.For, () => model.Described));

        cut.Find("label").TextContent.ShouldBe("С пояснением");
        cut.Find(".join-description").TextContent.ShouldBe("Пояснение из модели");
    }

    [Fact]
    public void FormRowFor_WithoutDisplayDescription_NoEmptyDescription()
    {
        using var ctx = new BunitContext();
        var model = new Model();
        var cut = ctx.Render<JoinFormRowFor<string>>(p => p
            .Add(x => x.For, () => model.Text));

        cut.FindAll(".join-description").ShouldBeEmpty();
    }

    [Fact]
    public void WithoutField_LabelHasNoFor()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinFormRow>(p => p
            .Add(x => x.Label, "Label")
            .AddChildContent("<button type=\"submit\">Сохранить</button>"));
        cut.Find("label").HasAttribute("for").ShouldBeFalse();
    }

    /// <summary>Строка без подписи (кнопки под полями) не оставляет скринридеру пустой &lt;label&gt;, поле на месте.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void WithoutLabel_NoLabelElement_FieldRendered(string? label)
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinFormRow>(p => p
            .Add(x => x.Label, label)
            .AddChildContent<JoinTextInput>(f => f.Add(x => x.Value, "текст")));

        cut.FindAll("label").ShouldBeEmpty();
        cut.Find("input").GetAttribute("value").ShouldBe("текст");
    }

    /// <summary>Строка формы не использует классы Bootstrap 3 — работает без Bootstrap (#6143).</summary>
    [Theory]
    [InlineData(null)] // в том числе строка-заглушка с пустой колонкой вместо подписи
    [InlineData("Label")]
    public void Markup_DoesNotUseBootstrapClasses(string? label)
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinFormRow>(p => p
            .Add(x => x.Label, label)
            .AddChildContent("<input />"));

        cut.Markup.ShouldNotContain("form-group");
        cut.Markup.ShouldNotContain("col-md-");
        cut.Markup.ShouldNotContain("control-label");
    }

    /// <summary>
    /// Каждое поле из Common, положенное в <see cref="JoinFormRowFor{T}"/> без явного id, само связывается с подписью:
    /// клик по подписи ставит фокус в поле.
    /// </summary>
    [Theory]
    [InlineData(nameof(JoinTextInput), "INPUT")]
    [InlineData(nameof(JoinPasswordInput), "INPUT")]
    [InlineData(nameof(JoinTextArea), "TEXTAREA")]
    [InlineData(nameof(JoinMarkdownTextArea), "TEXTAREA")]
    [InlineData(nameof(JoinCheckbox), "INPUT")]
    [InlineData(nameof(JoinInputNumber<>), "INPUT")]
    [InlineData(nameof(JoinRpgDatePicker), "INPUT")]
    [InlineData(nameof(JoinRpgTimePicker), "INPUT")]
    [InlineData(nameof(JoinEnumSelector<>), "SELECT")]
    [InlineData(nameof(JoinTimeZoneSelector), "SUMMARY")] // клик по подписи открывает список скриптом — см. JoinTypedSelector
    public void FormRowFor_LinksLabelToField(string field, string tagName)
    {
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        var model = new Model();
        var cut = ctx.Render<JoinFormRowFor<string>>(p => p
            .Add(x => x.For, () => model.Text)
            .AddChildContent(Field(field, model)));

        var target = cut.Find("label").GetAttribute("for");
        target.ShouldNotBeNullOrEmpty();
        cut.FindAll($"[id='{target}']").ShouldHaveSingleItem().TagName.ShouldBe(tagName);
    }

    /// <summary>
    /// &lt;summary&gt; списка не labelable, имя от &lt;label for&gt; он не получит. Скринридер должен прочитать
    /// подпись и выбранное значение — через aria-labelledby (#5443).
    /// </summary>
    [Fact]
    public void TypedSelectorInFormRow_NamedByLabelAndValue()
    {
        using var ctx = new BunitContext();
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        var model = new Model();
        var cut = ctx.Render<JoinFormRowFor<string>>(p => p
            .Add(x => x.For, () => model.Text)
            .AddChildContent(Field(nameof(JoinTimeZoneSelector), model)));

        var ids = cut.Find("summary").GetAttribute("aria-labelledby").ShouldNotBeNull().Split(' ');
        ids.Length.ShouldBe(2);
        cut.Find($"[id='{ids[0]}']").TextContent.ShouldBe("Текст");
        cut.Find($"[id='{ids[1]}']").TextContent.ShouldBe("(не выбран)");
    }

    /// <summary>Подпись строки подписывает первое поле; список вторым полем ею не называется.</summary>
    [Fact]
    public void TypedSelectorAsSecondField_NotNamedByRowLabel()
    {
        using var ctx = new BunitContext();
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        var cut = ctx.Render<JoinFormRow>(p => p
            .Add(x => x.Label, "Когда")
            .AddChildContent<JoinRpgDatePicker>(f => f.Add(x => x.Name, "date"))
            .AddChildContent<JoinTimeZoneSelector>());

        var summary = cut.Find("summary");
        summary.HasAttribute("id").ShouldBeFalse();
        summary.HasAttribute("aria-labelledby").ShouldBeFalse();
        cut.Find("label").GetAttribute("for").ShouldBe(cut.Find("input[type=date]").Id);
    }

    [Fact]
    public void FormRowFor_GeneratedIdContainsFieldName()
    {
        using var ctx = new BunitContext();
        var model = new Model();
        var cut = ctx.Render<JoinFormRowFor<string>>(p => p
            .Add(x => x.For, () => model.Text)
            .AddChildContent(Field(nameof(JoinTextInput), model)));

        cut.Find("input").Id.ShouldNotBeNull().ShouldContain(nameof(Model.Text));
    }

    [Fact]
    public void ExplicitFieldId_IsUsedByLabel()
    {
        using var ctx = new BunitContext();
        var model = new Model();
        var cut = ctx.Render<JoinFormRow>(p => p
            .Add(x => x.Label, "Label")
            .AddChildContent<JoinTextInput>(f => f
                .Add(x => x.Value, model.Text)
                .AddUnmatched("id", "my-field")));

        cut.Find("label").GetAttribute("for").ShouldBe("my-field");
        cut.Find("input").Id.ShouldBe("my-field");
    }

    /// <summary>
    /// Подпись одна — ссылается на первое поле строки. Второе поле не получает того же id,
    /// иначе в документе оказались бы два элемента с одним id.
    /// </summary>
    [Fact]
    public void TwoFieldsInRow_LabelPointsToFirst_IdsAreUnique()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinFormRow>(p => p
            .Add(x => x.Label, "Когда")
            .AddChildContent<JoinRpgDatePicker>(f => f.Add(x => x.Name, "date"))
            .AddChildContent<JoinRpgTimePicker>(f => f.Add(x => x.Name, "time")));

        var target = cut.Find("label").GetAttribute("for");
        cut.FindAll($"[id='{target}']").ShouldHaveSingleItem().GetAttribute("type").ShouldBe("date");
        cut.Find("input[type=time]").HasAttribute("id").ShouldBeFalse();
    }

    [Fact]
    public void EachRow_GetsOwnId()
    {
        using var ctx = new BunitContext();
        var model = new Model();
        RenderFragment rows = builder =>
        {
            for (var i = 0; i < 2; i++)
            {
                builder.OpenComponent<JoinFormRowFor<string>>(0);
                builder.AddComponentParameter(1, nameof(JoinFormRowFor<>.For), (System.Linq.Expressions.Expression<Func<string>>)(() => model.Text));
                builder.AddComponentParameter(2, nameof(JoinFormRowFor<>.ChildContent), Field(nameof(JoinTextInput), model));
                builder.CloseComponent();
            }
        };
        var cut = ctx.Render(rows);

        var ids = cut.FindAll("input").Select(input => input.Id).ToList();
        ids.Distinct().Count().ShouldBe(2);
        cut.FindAll("label").Select(label => label.GetAttribute("for")).ShouldBe(ids);
    }

    private static RenderFragment Field(string field, Model model) => builder =>
    {
        switch (field)
        {
            case nameof(JoinTextInput):
                builder.OpenComponent<JoinTextInput>(0);
                builder.AddComponentParameter(1, nameof(JoinTextInput.Value), model.Text);
                break;
            case nameof(JoinPasswordInput):
                builder.OpenComponent<JoinPasswordInput>(0);
                builder.AddComponentParameter(1, nameof(JoinPasswordInput.Value), model.Text);
                break;
            case nameof(JoinTextArea):
                builder.OpenComponent<JoinTextArea>(0);
                builder.AddComponentParameter(1, nameof(JoinTextArea.Value), model.Text);
                break;
            case nameof(JoinMarkdownTextArea):
                builder.OpenComponent<JoinMarkdownTextArea>(0);
                builder.AddComponentParameter(1, nameof(JoinMarkdownTextArea.Value), model.Text);
                break;
            case nameof(JoinCheckbox):
                builder.OpenComponent<JoinCheckbox>(0);
                builder.AddComponentParameter(1, nameof(JoinCheckbox.ValueExpression), (System.Linq.Expressions.Expression<Func<bool>>)(() => model.Flag));
                break;
            case nameof(JoinInputNumber<>):
                builder.OpenComponent<JoinInputNumber<int>>(0);
                builder.AddComponentParameter(1, nameof(JoinInputNumber<>.ValueExpression), (System.Linq.Expressions.Expression<Func<int>>)(() => model.Number));
                break;
            case nameof(JoinRpgDatePicker):
                builder.OpenComponent<JoinRpgDatePicker>(0);
                builder.AddComponentParameter(1, nameof(JoinRpgDatePicker.Name), "date");
                break;
            case nameof(JoinRpgTimePicker):
                builder.OpenComponent<JoinRpgTimePicker>(0);
                builder.AddComponentParameter(1, nameof(JoinRpgTimePicker.Name), "time");
                break;
            case nameof(JoinEnumSelector<>):
                builder.OpenComponent<JoinEnumSelector<DayOfWeek>>(0);
                builder.AddComponentParameter(1, nameof(JoinEnumSelector<>.Name), "day");
                break;
            case nameof(JoinTimeZoneSelector):
                builder.OpenComponent<JoinTimeZoneSelector>(0);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(field), field, null);
        }
        builder.CloseComponent();
    };

    private class Model
    {
        [Display(Name = "Текст")]
        public string Text { get; set; } = "";
        [Display(Name = "С пояснением", Description = "Пояснение из модели")]
        public string Described { get; set; } = "";
        public bool Flag { get; set; }
        public int Number { get; set; }
    }
}
