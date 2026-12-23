using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// Общий для семейства полей ввода контракт (стандарты 16, 18, 30): обязательность из <c>[Required]</c> на
/// свойстве привязки доходит до экранного диктора (<c>aria-required</c>), явно переданный <c>aria-required</c>
/// побеждает, <c>Disabled</c> и <c>ReadOnly</c> выводятся на нативный контрол. Подробности отдельных полей —
/// в их собственных тестах.
/// </summary>
public class InputFieldFamilyTest
{
    private sealed class Model
    {
        [Required]
        public string RequiredText { get; set; } = "";
        public string Text { get; set; } = "";

        [Required]
        public int? RequiredNumber { get; set; }
        public int? Number { get; set; }

        [Required]
        public DateOnly? RequiredDate { get; set; }
        public DateOnly? Date { get; set; }

        [Required]
        public TimeOnly? RequiredTime { get; set; }
        public TimeOnly? Time { get; set; }

        [Required]
        public VariationStyleEnum RequiredVariation { get; set; }
        public VariationStyleEnum Variation { get; set; }

        [Required]
        public string? RequiredTimeZone { get; set; }
        public string? TimeZone { get; set; }

        [Required]
        public string[] RequiredKeys { get; set; } = [];
        public string[] Keys { get; set; } = [];

        [Required]
        public IReadOnlyList<string> RequiredUsers { get; set; } = [];
        public IReadOnlyList<string> Users { get; set; } = [];

        public bool Flag { get; set; }
    }

    private static readonly string[] SelectorKeys = ["запись"];

    /// <summary>
    /// Поле с привязкой к свойству модели (с <c>[Required]</c> или без) и селектор элемента, на котором
    /// должен быть <c>aria-required</c>.
    /// </summary>
    private static (Type Type, Dictionary<string, object?> Parameters, string Selector) Field(string component, bool requiredOnModel)
    {
        var m = new Model();
        Expression<Func<T>> Pick<T>(Expression<Func<T>> required, Expression<Func<T>> optional) => requiredOnModel ? required : optional;

        return component switch
        {
            nameof(JoinTextInput) => (typeof(JoinTextInput), new()
            {
                ["Value"] = "",
                ["ValueExpression"] = Pick(() => m.RequiredText, () => m.Text),
            }, "input"),
            nameof(JoinPasswordInput) => (typeof(JoinPasswordInput), new()
            {
                ["Value"] = "",
                ["Purpose"] = PasswordPurpose.Current,
                ["ValueExpression"] = Pick(() => m.RequiredText, () => m.Text),
            }, "input"),
            "JoinInputNumber" => (typeof(JoinInputNumber<int?>), new()
            {
                ["Value"] = null,
                ["ValueExpression"] = Pick(() => m.RequiredNumber, () => m.Number),
            }, "input"),
            nameof(JoinTextArea) => (typeof(JoinTextArea), new()
            {
                ["Value"] = "",
                ["ValueExpression"] = Pick(() => m.RequiredText, () => m.Text),
            }, "textarea"),
            nameof(JoinMarkdownTextArea) => (typeof(JoinMarkdownTextArea), new()
            {
                ["Value"] = "",
                ["ValueExpression"] = Pick(() => m.RequiredText, () => m.Text),
            }, "textarea"),
            nameof(JoinDatePicker) => (typeof(JoinDatePicker), new()
            {
                ["Value"] = null,
                ["ValueExpression"] = Pick(() => m.RequiredDate, () => m.Date),
            }, "input"),
            nameof(JoinTimePicker) => (typeof(JoinTimePicker), new()
            {
                ["Value"] = null,
                ["ValueExpression"] = Pick(() => m.RequiredTime, () => m.Time),
            }, "input"),
            "JoinEnumSelector" => (typeof(JoinEnumSelector<VariationStyleEnum>), new()
            {
                ["Value"] = VariationStyleEnum.None,
                ["ValueExpression"] = Pick(() => m.RequiredVariation, () => m.Variation),
            }, "select"),
            "JoinEnumRadioGroup" => (typeof(JoinEnumRadioGroup<VariationStyleEnum>), new()
            {
                ["Value"] = VariationStyleEnum.None,
                ["ValueExpression"] = Pick(() => m.RequiredVariation, () => m.Variation),
            }, "[role=radiogroup]"),
            "JoinEnumTypedSelector" => (typeof(JoinEnumTypedSelector<VariationStyleEnum>), new()
            {
                ["Value"] = VariationStyleEnum.None,
                ["ValueExpression"] = Pick(() => m.RequiredVariation, () => m.Variation),
            }, ".join-typed-selector__list"),
            nameof(JoinTimeZoneSelector) => (typeof(JoinTimeZoneSelector), new()
            {
                ["Value"] = null,
                ["ValueExpression"] = Pick(() => m.RequiredTimeZone, () => m.TimeZone),
            }, ".join-typed-selector__list"),
            "JoinTypedSelector" => (typeof(JoinTypedSelector<string, string>), new()
            {
                ["Items"] = SelectorKeys,
                ["KeySelector"] = (Func<string, string>)(item => item),
                ["ToListItem"] = (Func<string, TypedSelectListItem<string>>)(item => new(item, item)),
                ["Values"] = Array.Empty<string>(),
                ["ValuesExpression"] = Pick(() => m.RequiredKeys, () => m.Keys),
            }, ".join-typed-selector__list"),
            nameof(JoinUserLinkEditor) => (typeof(JoinUserLinkEditor), new()
            {
                ["Values"] = Array.Empty<string>(),
                ["ValuesExpression"] = Pick(() => m.RequiredUsers, () => m.Users),
            }, "input"),
            nameof(JoinCheckbox) => (typeof(JoinCheckbox), new()
            {
                ["Value"] = false,
                ["ValueExpression"] = (Expression<Func<bool>>)(() => m.Flag),
            }, "input[type=checkbox]"),
            _ => throw new ArgumentOutOfRangeException(nameof(component), component, null),
        };
    }

    public static TheoryData<string> AllFields() =>
    [
        nameof(JoinTextInput),
        nameof(JoinPasswordInput),
        "JoinInputNumber",
        nameof(JoinTextArea),
        nameof(JoinMarkdownTextArea),
        nameof(JoinDatePicker),
        nameof(JoinTimePicker),
        "JoinEnumSelector",
        "JoinEnumRadioGroup",
        "JoinEnumTypedSelector",
        nameof(JoinTimeZoneSelector),
        "JoinTypedSelector",
        nameof(JoinUserLinkEditor),
    ];

    [Theory]
    [MemberData(nameof(AllFields))]
    public void RequiredOnModel_RendersAriaRequired(string component)
    {
        using var ctx = CreateContext();
        var (type, parameters, selector) = Field(component, requiredOnModel: true);

        var cut = ctx.Render(Fragment(type, parameters));

        cut.Find(selector).GetAttribute("aria-required").ShouldBe("true", cut.Markup);
    }

    [Theory]
    [MemberData(nameof(AllFields))]
    public void NoRequiredOnModel_NoAriaRequired(string component)
    {
        using var ctx = CreateContext();
        var (type, parameters, _) = Field(component, requiredOnModel: false);

        var cut = ctx.Render(Fragment(type, parameters));

        cut.FindAll("[aria-required]").ShouldBeEmpty(cut.Markup);
    }

    [Theory]
    [MemberData(nameof(AllFields))]
    public void RequiredParameter_RendersAriaRequired(string component)
    {
        using var ctx = CreateContext();
        var (type, parameters, selector) = Field(component, requiredOnModel: false);
        parameters["Required"] = true;

        var cut = ctx.Render(Fragment(type, parameters));

        cut.Find(selector).GetAttribute("aria-required").ShouldBe("true", cut.Markup);
    }

    /// <summary>Явно переданный aria-required побеждает выведенный из модели — у полей, где атрибуты уходят на сам элемент.</summary>
    [Theory]
    [InlineData(nameof(JoinTextInput))]
    [InlineData(nameof(JoinPasswordInput))]
    [InlineData("JoinInputNumber")]
    [InlineData(nameof(JoinTextArea))]
    [InlineData(nameof(JoinMarkdownTextArea))]
    [InlineData(nameof(JoinDatePicker))]
    [InlineData(nameof(JoinTimePicker))]
    [InlineData("JoinEnumSelector")]
    [InlineData("JoinEnumRadioGroup")]
    public void ExplicitAriaRequired_Wins(string component)
    {
        using var ctx = CreateContext();
        var (type, parameters, selector) = Field(component, requiredOnModel: true);
        parameters["aria-required"] = "false";

        var cut = ctx.Render(Fragment(type, parameters));

        cut.Find(selector).GetAttribute("aria-required").ShouldBe("false", cut.Markup);
    }

    /// <summary>
    /// Стандарт 17: поле с сообщением в <c>EditContext</c> выводит <c>aria-invalid="true"</c> туда же, куда
    /// <c>aria-required</c>, а внутри <see cref="JoinFormRowFor{T}"/> ссылается через <c>aria-describedby</c> на
    /// сообщение строки. Галочки нет в <see cref="AllFields"/> (обязательность у неё — только <c>[BooleanRequired]</c>),
    /// здесь она есть.
    /// </summary>
    [Theory]
    [MemberData(nameof(AllFields))]
    [InlineData(nameof(JoinCheckbox))]
    public void ErrorInEditContext_InvalidAndDescribedByRowMessage(string component)
    {
        using var ctx = CreateContext();
        var (type, parameters, selector) = Field(component, requiredOnModel: false);
        var (editContext, messages, field, expression) = Bind(parameters);
        messages.Add(field, "Ошибка поля");

        var cut = ctx.Render(InFormRow(editContext, expression, type, parameters));

        var control = cut.Find(selector);
        control.GetAttribute("aria-invalid").ShouldBe("true", cut.Markup);
        var message = cut.Find($"#{control.GetAttribute("aria-describedby")}");
        message.TextContent.Trim().ShouldBe("Ошибка поля");
        message.GetAttribute("role").ShouldBe("alert");
        cut.FindAll(".join-form-row__message").Count.ShouldBe(1, cut.Markup);
    }

    /// <summary>Ошибку исправили — поле перерисовывается само и снимает <c>aria-invalid</c> и ссылку на сообщение.</summary>
    [Theory]
    [MemberData(nameof(AllFields))]
    [InlineData(nameof(JoinCheckbox))]
    public void ErrorFixed_AttributesRemoved(string component)
    {
        using var ctx = CreateContext();
        var (type, parameters, selector) = Field(component, requiredOnModel: false);
        var (editContext, messages, field, expression) = Bind(parameters);
        messages.Add(field, "Ошибка поля");
        var cut = ctx.Render(InFormRow(editContext, expression, type, parameters));
        cut.Find(selector).GetAttribute("aria-invalid").ShouldBe("true");

        messages.Clear();
        cut.InvokeAsync(editContext.NotifyValidationStateChanged);

        var control = cut.Find(selector);
        control.HasAttribute("aria-invalid").ShouldBeFalse(cut.Markup);
        control.HasAttribute("aria-describedby").ShouldBeFalse(cut.Markup);
        cut.Find(".join-form-row__message").TextContent.Trim().ShouldBeEmpty();
    }

    /// <summary>
    /// Множественный JoinTypedSelector: у списка галочек роли с aria-invalid нет — атрибут и ссылку на сообщение
    /// несёт каждая галочка; свёрнутый переключатель ссылается на сообщение и выделен модификатором.
    /// </summary>
    [Fact]
    public void MultipleTypedSelector_ErrorOnEveryCheckboxAndToggle()
    {
        using var ctx = CreateContext();
        var (type, parameters, _) = Field("JoinTypedSelector", requiredOnModel: false);
        parameters["Multiple"] = true;
        var (editContext, messages, field, expression) = Bind(parameters);
        messages.Add(field, "Ошибка поля");

        var cut = ctx.Render(InFormRow(editContext, expression, type, parameters));

        var messageId = cut.Find(".join-form-row__message").Id;
        cut.Find(".join-typed-selector__list").HasAttribute("aria-invalid").ShouldBeFalse(cut.Markup);
        var checkboxes = cut.FindAll("input[type=checkbox]");
        checkboxes.ShouldNotBeEmpty();
        checkboxes.ShouldAllBe(c => c.GetAttribute("aria-invalid") == "true" && c.GetAttribute("aria-describedby") == messageId);
        cut.Find(".join-typed-selector__toggle").GetAttribute("aria-describedby").ShouldBe(messageId);
        cut.Find(".join-typed-selector").ClassList.ShouldContain("join-typed-selector--invalid");
    }

    /// <summary>
    /// Обязательный JoinTypedSelector с ошибкой: свёрнутый переключатель ссылается и на пометку обязательности
    /// (стандарт 16), и на сообщение строки (стандарт 17) — оба id через пробел, ни один не вытесняет другой.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RequiredInvalidTypedSelector_ToggleDescribedByRequiredAndMessage(bool multiple)
    {
        using var ctx = CreateContext();
        var (type, parameters, _) = Field("JoinTypedSelector", requiredOnModel: true);
        parameters["Multiple"] = multiple;
        var (editContext, messages, field, expression) = Bind(parameters);
        messages.Add(field, "Ошибка поля");

        var cut = ctx.Render(InFormRow(editContext, expression, type, parameters));

        var ids = cut.Find(".join-typed-selector__toggle").GetAttribute("aria-describedby")!.Split(' ');
        ids.Length.ShouldBe(2, cut.Markup);
        ids.Select(id => cut.Find($"#{id}").TextContent.Trim())
            .ShouldBe(["Обязательное поле", "Ошибка поля"], cut.Markup);
    }

    /// <summary>Необязательный одиночный селектор — группа радиокнопок только пока есть ошибка.</summary>
    [Fact]
    public void OptionalTypedSelector_RadioGroupOnlyWhileInvalid()
    {
        using var ctx = CreateContext();
        var (type, parameters, _) = Field("JoinTypedSelector", requiredOnModel: false);
        var (editContext, messages, field, expression) = Bind(parameters);
        messages.Add(field, "Ошибка поля");
        var cut = ctx.Render(InFormRow(editContext, expression, type, parameters));
        cut.Find(".join-typed-selector__list").GetAttribute("role").ShouldBe("radiogroup");

        messages.Clear();
        cut.InvokeAsync(editContext.NotifyValidationStateChanged);

        cut.Find(".join-typed-selector__list").HasAttribute("role").ShouldBeFalse(cut.Markup);
        cut.FindAll("li[role]").ShouldBeEmpty();
        cut.Find(".join-typed-selector__toggle").HasAttribute("aria-describedby").ShouldBeFalse();
        cut.Find(".join-typed-selector").ClassList.ShouldNotContain("join-typed-selector--invalid");
    }

    /// <summary>Нативное текстовое поле в строке не выводит своё место для сообщения jquery.validate — им служит сообщение строки.</summary>
    [Theory]
    [MemberData(nameof(TextLikeFields))]
    [InlineData(nameof(JoinPasswordInput))]
    public void RequiredInFormRow_OneMessagePlaceWithFieldName(string component)
    {
        using var ctx = CreateContext();
        var (type, parameters, selector) = Field(component, requiredOnModel: true);
        var (editContext, _, _, expression) = Bind(parameters);

        var cut = ctx.Render(InFormRow(editContext, expression, type, parameters));

        var places = cut.FindAll("[data-valmsg-for]");
        places.Count.ShouldBe(1, cut.Markup);
        places[0].ClassList.ShouldContain("join-form-row__message");
        places[0].GetAttribute("data-valmsg-for").ShouldBe(cut.Find(selector).GetAttribute("name"));
    }

    private static (EditContext EditContext, ValidationMessageStore Messages, FieldIdentifier Field, LambdaExpression Expression) Bind(
        Dictionary<string, object?> parameters)
    {
        var expression = (LambdaExpression)(parameters.GetValueOrDefault("ValueExpression") ?? parameters["ValuesExpression"])!;
        var member = (MemberExpression)expression.Body;
        var model = Expression.Lambda(member.Expression!).Compile().DynamicInvoke()!;
        var editContext = new EditContext(model);
        return (editContext, new ValidationMessageStore(editContext), new FieldIdentifier(model, member.Member.Name), expression);
    }

    /// <summary>Поле в строке <see cref="JoinFormRowFor{T}"/> по тому же свойству внутри формы с <paramref name="editContext"/>.</summary>
    private static RenderFragment InFormRow(
        EditContext editContext, LambdaExpression expression, Type type, Dictionary<string, object?> parameters) => builder =>
    {
        builder.OpenComponent<CascadingValue<EditContext>>(0);
        builder.AddComponentParameter(1, nameof(CascadingValue<EditContext>.Value), editContext);
        builder.AddComponentParameter(2, nameof(CascadingValue<EditContext>.ChildContent), (RenderFragment)(row =>
        {
            row.OpenComponent(0, typeof(JoinFormRowFor<>).MakeGenericType(expression.ReturnType));
            row.AddComponentParameter(1, "For", expression);
            row.AddComponentParameter(2, "ChildContent", Fragment(type, parameters));
            row.CloseComponent();
        }));
        builder.CloseComponent();
    };

    public static TheoryData<string> TextLikeFields() =>
    [
        nameof(JoinTextInput),
        "JoinInputNumber",
        nameof(JoinTextArea),
        nameof(JoinMarkdownTextArea),
        nameof(JoinDatePicker),
        nameof(JoinTimePicker),
    ];

    /// <summary>Нативные текстовые поля — ещё и клиентская валидация jquery.validate (стандарт 16).</summary>
    [Theory]
    [MemberData(nameof(TextLikeFields))]
    [InlineData(nameof(JoinPasswordInput))]
    public void RequiredOnModel_RendersDataValAndMessagePlace(string component)
    {
        using var ctx = CreateContext();
        var (type, parameters, selector) = Field(component, requiredOnModel: true);

        var cut = ctx.Render(Fragment(type, parameters));

        var control = cut.Find(selector);
        control.GetAttribute("data-val").ShouldBe("true");
        control.GetAttribute("data-val-required").ShouldBe("Это поле обязательно к заполнению");
        cut.Find(".join-input__message").GetAttribute("data-valmsg-for").ShouldBe(control.GetAttribute("name"));
    }

    [Theory]
    [MemberData(nameof(TextLikeFields))]
    [InlineData(nameof(JoinPasswordInput))]
    public void Disabled_RendersDisabledOnControl(string component)
    {
        using var ctx = CreateContext();
        var (type, parameters, selector) = Field(component, requiredOnModel: false);
        parameters["Disabled"] = true;

        var cut = ctx.Render(Fragment(type, parameters));

        cut.Find(selector).HasAttribute("disabled").ShouldBeTrue(cut.Markup);
    }

    [Theory]
    [MemberData(nameof(TextLikeFields))]
    public void ReadOnly_RendersReadonlyOnControl(string component)
    {
        using var ctx = CreateContext();
        var (type, parameters, selector) = Field(component, requiredOnModel: false);
        parameters["ReadOnly"] = true;

        var cut = ctx.Render(Fragment(type, parameters));

        var control = cut.Find(selector);
        control.HasAttribute("readonly").ShouldBeTrue(cut.Markup);
        control.HasAttribute("disabled").ShouldBeFalse();
    }

    [Theory]
    [MemberData(nameof(TextLikeFields))]
    [InlineData(nameof(JoinPasswordInput))]
    public void ByDefault_NotDisabledAndNotReadonly(string component)
    {
        using var ctx = CreateContext();
        var (type, parameters, selector) = Field(component, requiredOnModel: false);

        var cut = ctx.Render(Fragment(type, parameters));

        var control = cut.Find(selector);
        control.HasAttribute("disabled").ShouldBeFalse();
        control.HasAttribute("readonly").ShouldBeFalse();
    }

    private static BunitContext CreateContext()
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        return ctx;
    }

    private static RenderFragment Fragment(Type type, Dictionary<string, object?> parameters) => builder =>
    {
        builder.OpenComponent(0, type);
        var sequence = 1;
        foreach (var (name, value) in parameters)
        {
            builder.AddAttribute(sequence++, name, value);
        }

        builder.CloseComponent();
    };
}
