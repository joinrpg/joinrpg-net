using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace JoinRpg.Common.WebComponents.Test;

public class JoinEnumRadioGroupTest
{
    private enum Choice
    {
        First,
        Second,
    }

    private enum ChoiceWithDescription
    {
        [Description("Пояснение к первому")]
        First,
        Second,
    }

    private sealed class FormModel
    {
        [Display(Name = "Режим")]
        public Choice Mode { get; set; }
    }

    /// <summary>Модель как у страницы: свойство компонента под [SupplyParameterFromForm].</summary>
    private FormModel Input { get; } = new();

    private static BunitContext NewContext(bool interactive = true)
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.SetRendererInfo(new RendererInfo(interactive ? "WebAssembly" : "Static", isInteractive: interactive));
        return ctx;
    }

    /// <summary>
    /// Компонент умеет работать без <c>ValueExpression</c> (все вызовы в порталах идут через
    /// <c>@bind</c>, но выражение — необязательный параметр): раньше он падал в <c>OnInitialized</c>,
    /// если выражение не передано.
    /// </summary>
    [Fact]
    public void WithoutExpression_DoesNotThrowAndDoesNotNotify()
    {
        using var ctx = new BunitContext();
        var editContext = new EditContext(new FormModel());
        var notifications = 0;
        editContext.OnFieldChanged += (_, _) => notifications++;

        var cut = ctx.Render<JoinEnumRadioGroup<Choice>>(p => p
            .AddCascadingValue(editContext)
            .Add(x => x.Value, Choice.First));

        cut.FindAll("input")[1].Change("Second");

        notifications.ShouldBe(0);
    }

    /// <summary>
    /// В <c>EditForm</c> валидация перерисовывает сообщение об ошибке и состояние кнопки по событию
    /// <c>OnFieldChanged</c> — выбор пункта должен его порождать.
    /// </summary>
    [Fact]
    public void Selecting_NotifiesEditContextThatFieldChanged()
    {
        using var ctx = new BunitContext();
        var model = new FormModel();
        var editContext = new EditContext(model);
        var changedFields = new List<string>();
        editContext.OnFieldChanged += (_, args) => changedFields.Add(args.FieldIdentifier.FieldName);

        var cut = ctx.Render<JoinEnumRadioGroup<Choice>>(p => p
            .AddCascadingValue(editContext)
            .Add(x => x.Value, model.Mode)
            .Add(x => x.ValueExpression, () => model.Mode)
            .Add(x => x.ValueChanged, v => model.Mode = v));

        cut.FindAll("input")[1].Change("Second");

        model.Mode.ShouldBe(Choice.Second);
        changedFields.ShouldBe([nameof(FormModel.Mode)]);
    }

    /// <summary>
    /// Описание значения оформляется через <see cref="JoinDescription"/>, а не классом
    /// <c>help-block</c> из Bootstrap 3 — компонент должен работать без Bootstrap.
    /// </summary>
    [Fact]
    public void Description_RendersWithJoinDescriptionNotBootstrapHelpBlock()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<JoinEnumRadioGroup<ChoiceWithDescription>>(p => p
            .Add(x => x.Value, ChoiceWithDescription.First));

        cut.Find(".join-description").TextContent.ShouldBe("Пояснение к первому");
        cut.FindAll(".help-block").ShouldBeEmpty();
    }

    [Fact]
    public void ChangingValueOutside_ChecksOtherOption()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinEnumRadioGroup<Choice>>(p => p.Add(x => x.Value, Choice.First));

        cut.Render(p => p.Add(x => x.Value, Choice.Second));

        CheckedValues(cut).ShouldBe(["Second"]);
    }

    [Fact]
    public void Items_LimitsAndOrdersOptions()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinEnumRadioGroup<Choice>>(p => p
            .Add(x => x.Value, Choice.Second)
            .Add(x => x.Items, [Choice.Second, Choice.First]));

        cut.FindAll("input[type=radio]").Select(i => i.GetAttribute("value")).ShouldBe(["Second", "First"]);
    }

    /// <summary>Без Blazor форма постит выбранный вариант: у радиокнопок есть name, value и checked.</summary>
    [Fact]
    public void StaticForm_NameIsBindingPath_AndSelectedOptionIsChecked()
    {
        Input.Mode = Choice.Second;
        using var ctx = NewContext(interactive: false);
        var cut = ctx.Render<JoinEditForm>(p => p
            .Add(x => x.FormName, "settings")
            .Add(x => x.Static, true)
            .Add(x => x.EditContext, new EditContext(Input))
            .AddChildContent<JoinEnumRadioGroup<Choice>>(f => f
                .Add(x => x.Value, Input.Mode)
                .Add(x => x.ValueChanged, _ => { })
                .Add(x => x.ValueExpression, () => Input.Mode)));

        cut.FindAll("input[type=radio]").Select(i => i.GetAttribute("name")).ShouldAllBe(name => name == "Input.Mode");
        CheckedValues(cut).ShouldBe(["Second"]);
    }

    /// <summary>Внутри интерактивной JoinEditForm производное имя получает префикс FormName.</summary>
    [Fact]
    public void NameScope_PrefixesDerivedName()
    {
        using var ctx = NewContext();
        var model = new FormModel();
        var cut = ctx.Render<JoinEditForm>(p => p
            .Add(x => x.FormName, "settings")
            .Add(x => x.EditContext, new EditContext(model))
            .AddChildContent<JoinEnumRadioGroup<Choice>>(f => f
                .Add(x => x.Value, model.Mode)
                .Add(x => x.ValueChanged, _ => { })
                .Add(x => x.ValueExpression, () => model.Mode)));

        cut.FindAll("input[type=radio]").Select(i => i.GetAttribute("name")).ShouldAllBe(name => name == "settings.Mode");
    }

    [Fact]
    public void ExplicitName_WinsOverExpressionAndScope()
    {
        using var ctx = NewContext();
        var model = new FormModel();
        var cut = ctx.Render<JoinEditForm>(p => p
            .Add(x => x.FormName, "settings")
            .Add(x => x.EditContext, new EditContext(model))
            .AddChildContent<JoinEnumRadioGroup<Choice>>(f => f
                .Add(x => x.Value, model.Mode)
                .Add(x => x.ValueExpression, () => model.Mode)
                .Add(x => x.Name, "Custom.Mode")));

        cut.FindAll("input[type=radio]").Select(i => i.GetAttribute("name")).ShouldAllBe(name => name == "Custom.Mode");
    }

    /// <summary>Без Name и выражения радиокнопки всё равно группируются браузером — общим сгенерированным именем.</summary>
    [Fact]
    public void WithoutNameAndExpression_OptionsShareGeneratedName()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinEnumRadioGroup<Choice>>(p => p.Add(x => x.Value, Choice.First));

        var names = cut.FindAll("input[type=radio]").Select(i => i.GetAttribute("name")).Distinct().ToList();
        names.ShouldHaveSingleItem().ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public void AdditionalAttributes_GoToRoot_ClassIsAppended()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinEnumRadioGroup<Choice>>(p => p
            .Add(x => x.Value, Choice.First)
            .AddUnmatched("class", "my-group")
            .AddUnmatched("data-test", "x"));

        var root = cut.Find("[role=radiogroup]");
        root.ClassList.ShouldContain("join-enum-radio-group");
        root.ClassList.ShouldContain("my-group");
        root.GetAttribute("data-test").ShouldBe("x");
    }

    /// <summary>
    /// Disabled отключает все варианты, а выбранное значение всё равно постится: отключённая
    /// радиокнопка в форму не попадает, его несёт скрытое поле.
    /// </summary>
    [Fact]
    public void Disabled_DisablesAllOptions_AndPostsValueViaHidden()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinEnumRadioGroup<Choice>>(p => p
            .Add(x => x.Value, Choice.Second)
            .Add(x => x.Name, "Mode")
            .Add(x => x.Disabled, true));

        cut.FindAll("input[type=radio]").ShouldAllBe(i => i.HasAttribute("disabled"));
        var hidden = cut.Find("input[type=hidden]");
        hidden.GetAttribute("name").ShouldBe("Mode");
        hidden.GetAttribute("value").ShouldBe("Second");
    }

    [Fact]
    public void NotDisabled_NoHiddenField()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinEnumRadioGroup<Choice>>(p => p.Add(x => x.Value, Choice.First));

        cut.FindAll("input[type=radio]").ShouldAllBe(i => !i.HasAttribute("disabled"));
        cut.FindAll("input[type=hidden]").ShouldBeEmpty();
    }

    /// <summary>Внутри <c>&lt;fieldset disabled&gt;</c> браузер отключает все варианты.</summary>
    [Fact]
    public void InsideDisabledFieldset_AllOptionsDisabled()
    {
        using var ctx = new BunitContext();
        RenderFragment content = builder =>
        {
            builder.OpenElement(0, "fieldset");
            builder.AddAttribute(1, "disabled", true);
            builder.OpenComponent<JoinEnumRadioGroup<Choice>>(2);
            builder.AddComponentParameter(3, nameof(JoinEnumRadioGroup<>.Value), Choice.First);
            builder.CloseComponent();
            builder.CloseElement();
        };
        var cut = ctx.Render(content);

        cut.FindAll("input[type=radio]:disabled").Count.ShouldBe(2);
    }

    /// <summary>
    /// #5444: у группы нет одного контрола для &lt;label for&gt;, поэтому подпись строки даёт ей
    /// доступное имя через role="radiogroup" + aria-labelledby, а у подписи нет for.
    /// </summary>
    [Fact]
    public void InFormRowFor_GroupIsNamedByRowLabel()
    {
        using var ctx = NewContext();
        var model = new FormModel();
        var cut = ctx.Render<JoinFormRowFor<Choice>>(p => p
            .Add(x => x.For, () => model.Mode)
            .AddChildContent<JoinEnumRadioGroup<Choice>>(f => f
                .Add(x => x.Value, model.Mode)
                .Add(x => x.ValueExpression, () => model.Mode)));

        var labelledBy = cut.Find("[role=radiogroup]").GetAttribute("aria-labelledby").ShouldNotBeNull();
        cut.Find($"[id='{labelledBy}']").TextContent.ShouldBe("Режим");
        cut.Find("label.join-form-row__label").HasAttribute("for").ShouldBeFalse();
    }

    /// <summary>Вне строки формы переданный <c>aria-labelledby</c> (группа под своим заголовком) не теряется.</summary>
    [Fact]
    public void OutsideFormRow_ExplicitLabelledByIsKept()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinEnumRadioGroup<Choice>>(p => p
            .Add(x => x.Value, Choice.First)
            .AddUnmatched("aria-labelledby", "my-header"));

        cut.Find("[role=radiogroup]").GetAttribute("aria-labelledby").ShouldBe("my-header");
    }

    /// <summary>Строка без подписи не выводит элемент с id подписи — ссылаться не на что.</summary>
    [Fact]
    public void InFormRowWithoutLabel_NoLabelledBy()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<JoinFormRow>(p => p
            .AddChildContent<JoinEnumRadioGroup<Choice>>(f => f.Add(x => x.Value, Choice.First)));

        cut.Find("[role=radiogroup]").HasAttribute("aria-labelledby").ShouldBeFalse();
    }

    /// <summary>Подпись строки подписывает первое поле; группа вторым полем ею не называется.</summary>
    [Fact]
    public void AsSecondFieldInRow_NotNamedByRowLabel()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<JoinFormRow>(p => p
            .Add(x => x.Label, "Когда")
            .AddChildContent<JoinRpgDatePicker>(f => f.Add(x => x.Name, "date"))
            .AddChildContent<JoinEnumRadioGroup<Choice>>(f => f.Add(x => x.Value, Choice.First)));

        cut.Find("[role=radiogroup]").HasAttribute("aria-labelledby").ShouldBeFalse();
        cut.Find("label").GetAttribute("for").ShouldBe(cut.Find("input[type=date]").Id);
    }

    private static IEnumerable<string?> CheckedValues<TComponent>(IRenderedComponent<TComponent> cut)
        where TComponent : Microsoft.AspNetCore.Components.IComponent
        => cut.FindAll("input[type=radio]").Where(i => i.HasAttribute("checked")).Select(i => i.GetAttribute("value"));
}
