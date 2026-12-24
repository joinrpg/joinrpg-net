using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// Невалидное состояние поля (стандарт 17) на образце <see cref="JoinTextInput"/> в <see cref="JoinFormRowFor{T}"/>:
/// <c>aria-invalid</c>, <c>aria-describedby</c> на сообщение строки, одно сообщение на строку.
/// </summary>
public class FieldInvalidStateTest
{
    private sealed class Model
    {
        [Required]
        public string Name { get; set; } = "";

        public string Other { get; set; } = "";

        public int Number { get; set; }
    }

    private const string Error = "Укажите имя";

    [Fact]
    public void ErrorInEditContext_InputIsInvalidAndDescribedByRowMessage()
    {
        using var ctx = new BunitContext();
        var model = new Model();
        var editContext = new EditContext(model);
        var messages = new ValidationMessageStore(editContext);
        var cut = RenderRow(ctx, editContext, () => model.Name);

        messages.Add(() => model.Name, Error);
        cut.InvokeAsync(editContext.NotifyValidationStateChanged);

        var input = cut.Find("input");
        input.GetAttribute("aria-invalid").ShouldBe("true", cut.Markup);
        var message = cut.Find($"#{input.GetAttribute("aria-describedby")}");
        message.TextContent.Trim().ShouldBe(Error);
        message.GetAttribute("role").ShouldBe("alert");
    }

    [Fact]
    public void ErrorFixed_AttributesAreRemoved()
    {
        using var ctx = new BunitContext();
        var model = new Model();
        var editContext = new EditContext(model);
        var messages = new ValidationMessageStore(editContext);
        messages.Add(() => model.Name, Error);
        var cut = RenderRow(ctx, editContext, () => model.Name);
        cut.Find("input").GetAttribute("aria-invalid").ShouldBe("true");

        messages.Clear();
        cut.InvokeAsync(editContext.NotifyValidationStateChanged);

        var input = cut.Find("input");
        input.HasAttribute("aria-invalid").ShouldBeFalse(cut.Markup);
        input.HasAttribute("aria-describedby").ShouldBeFalse(cut.Markup);
    }

    [Fact]
    public void ErrorOfOtherField_InputIsValid()
    {
        using var ctx = new BunitContext();
        var model = new Model();
        var editContext = new EditContext(model);
        new ValidationMessageStore(editContext).Add(() => model.Other, Error);

        var cut = RenderRow(ctx, editContext, () => model.Name);

        var input = cut.Find("input");
        input.HasAttribute("aria-invalid").ShouldBeFalse(cut.Markup);
        input.HasAttribute("aria-describedby").ShouldBeFalse(cut.Markup);
    }

    /// <summary>Переданный aria-describedby (например, на подсказку) не теряется, а дополняется id сообщения.</summary>
    [Fact]
    public void PassedAriaDescribedBy_IsAppendedNotReplaced()
    {
        using var ctx = new BunitContext();
        var model = new Model();
        var editContext = new EditContext(model);
        new ValidationMessageStore(editContext).Add(() => model.Name, Error);

        var cut = RenderRow(ctx, editContext, () => model.Name, ("aria-describedby", "hint"));

        var describedBy = cut.Find("input").GetAttribute("aria-describedby")!.Split(' ');
        describedBy.Length.ShouldBe(2);
        describedBy[0].ShouldBe("hint");
        cut.Find($"#{describedBy[1]}").TextContent.Trim().ShouldBe(Error);
    }

    [Fact]
    public void PassedAriaDescribedBy_ValidField_KeptAsIs()
    {
        using var ctx = new BunitContext();
        var model = new Model();

        var cut = RenderRow(ctx, new EditContext(model), () => model.Name, ("aria-describedby", "hint"));

        cut.Find("input").GetAttribute("aria-describedby").ShouldBe("hint");
    }

    [Fact]
    public void ExplicitAriaInvalid_Wins()
    {
        using var ctx = new BunitContext();
        var model = new Model();
        var editContext = new EditContext(model);
        new ValidationMessageStore(editContext).Add(() => model.Name, Error);

        var cut = RenderRow(ctx, editContext, () => model.Name, ("aria-invalid", "false"));

        cut.Find("input").GetAttribute("aria-invalid").ShouldBe("false");
    }

    /// <summary>
    /// Статическая форма после серверной валидации: обязательное поле в строке не выводит своё место для
    /// сообщения jquery.validate — им служит сообщение строки, поэтому сообщение на поле ровно одно.
    /// </summary>
    [Fact]
    public void RequiredInFormRowFor_AfterServerValidation_ExactlyOneMessage()
    {
        using var ctx = new BunitContext();
        var model = new Model();
        var editContext = new EditContext(model);
        new ValidationMessageStore(editContext).Add(() => model.Name, Error);

        var cut = RenderRow(ctx, editContext, () => model.Name);

        var input = cut.Find("input");
        input.GetAttribute("data-val").ShouldBe("true");
        var places = cut.FindAll(".join-input__message, .join-form-row__message");
        places.Count.ShouldBe(1, cut.Markup);
        places[0].GetAttribute("data-valmsg-for").ShouldBe(input.GetAttribute("name"));
        places[0].GetAttribute("data-valmsg-replace").ShouldBe("true");
        cut.FindAll("[data-valmsg-for]").Count.ShouldBe(1, cut.Markup);
        places[0].TextContent.Trim().ShouldBe(Error);
    }

    /// <summary>Поле вне JoinFormRowFor: aria-invalid есть, ссылаться не на что, место для сообщения jquery.validate — своё.</summary>
    [Fact]
    public void OutsideFormRowFor_InvalidWithoutDescribedBy()
    {
        using var ctx = new BunitContext();
        var model = new Model();
        var editContext = new EditContext(model);
        new ValidationMessageStore(editContext).Add(() => model.Name, Error);

        var cut = ctx.Render<CascadingValue<EditContext>>(p => p
            .Add(x => x.Value, editContext)
            .AddChildContent<JoinTextInput>(f => f
                .Add(x => x.Value, "")
                .Add(x => x.ValueExpression, () => model.Name)));

        var input = cut.Find("input");
        input.GetAttribute("aria-invalid").ShouldBe("true");
        input.HasAttribute("aria-describedby").ShouldBeFalse();
        cut.Find("span.join-input__message").GetAttribute("data-valmsg-for").ShouldBe("Name");
    }

    /// <summary>Сообщение строки достаётся первому полю; второе выводит своё место для сообщения, как вне строки.</summary>
    [Fact]
    public void SecondFieldInRow_KeepsOwnMessagePlace()
    {
        using var ctx = new BunitContext();
        var model = new Model();

        var cut = ctx.Render<JoinFormRowFor<string>>(p => p
            .Add(x => x.For, () => model.Name)
            .AddChildContent<JoinTextInput>(f => f
                .Add(x => x.Value, "")
                .Add(x => x.ValueExpression, () => model.Name))
            .AddChildContent<JoinTextInput>(f => f
                .Add(x => x.Value, "")
                .Add(x => x.Name, "Second")
                .Add(x => x.Required, true)));

        cut.FindAll("[data-valmsg-for]").Select(e => e.GetAttribute("data-valmsg-for"))
            .ShouldBe(["Second", "Name"], ignoreOrder: true);
    }

    /// <summary>Строка без поля, забравшего сообщение, не выдаёт себя за место для сообщения jquery.validate.</summary>
    [Fact]
    public void RowWithoutField_MessageHasNoValmsgFor()
    {
        using var ctx = new BunitContext();
        var model = new Model();

        var cut = ctx.Render<JoinFormRowFor<string>>(p => p.Add(x => x.For, () => model.Name));

        var message = cut.Find(".join-form-row__message");
        message.HasAttribute("data-valmsg-for").ShouldBeFalse();
        message.GetAttribute("role").ShouldBe("alert");
    }

    /// <summary>
    /// Поле без привязки к модели (внутренний JoinTextInput составного поля, например строки JoinUserLinkEditor)
    /// сообщение строки не забирает: выводит своё место для сообщения, у строки нет data-valmsg-for.
    /// </summary>
    [Fact]
    public void UnboundFieldInRow_DoesNotClaimRowMessage()
    {
        using var ctx = new BunitContext();
        var model = new Model();

        var cut = ctx.Render<JoinFormRowFor<string>>(p => p
            .Add(x => x.For, () => model.Name)
            .AddChildContent<JoinTextInput>(f => f
                .Add(x => x.Value, "")
                .Add(x => x.Name, "Inner")
                .Add(x => x.Required, true)));

        cut.Find(".join-form-row__message").HasAttribute("data-valmsg-for").ShouldBeFalse(cut.Markup);
        cut.Find("span.join-input__message").GetAttribute("data-valmsg-for").ShouldBe("Inner");
    }

    /// <summary>Удалённое поле возвращает сообщение строки: у строки не остаётся data-valmsg-for на исчезнувшее поле.</summary>
    [Fact]
    public void RemovedField_ReleasesRowMessage()
    {
        using var ctx = new BunitContext();
        var model = new Model();
        var cut = ctx.Render<JoinFormRowFor<string>>(p => p
            .Add(x => x.For, () => model.Name)
            .AddChildContent<JoinTextInput>(f => f
                .Add(x => x.Value, "")
                .Add(x => x.ValueExpression, () => model.Name)));
        cut.Find(".join-form-row__message").GetAttribute("data-valmsg-for").ShouldBe("Name");

        cut.Render(p => p.AddChildContent("<span>без поля</span>"));

        cut.Find(".join-form-row__message").HasAttribute("data-valmsg-for").ShouldBeFalse(cut.Markup);
    }

    /// <summary>После удаления поле и строка отписаны от валидации формы: её изменение их не трогает.</summary>
    [Fact]
    public void Disposed_UnsubscribedFromEditContext()
    {
        using var ctx = new BunitContext();
        var model = new Model();
        var editContext = new EditContext(model);
        var cut = RenderRow(ctx, editContext, () => model.Name);

        cut.Render(p => p.Add(x => x.Value, editContext).AddChildContent("<span>без строки</span>"));

        Should.NotThrow(() => cut.InvokeAsync(editContext.NotifyValidationStateChanged));
        cut.FindAll("input").ShouldBeEmpty();
    }

    /// <summary>
    /// Статический рендер (SSR-форма после серверной валидации): строка перерисовывается после того, как поле
    /// забрало сообщение, ещё до выдачи HTML — data-valmsg-for и aria-describedby уже в разметке.
    /// </summary>
    [Fact]
    public async Task StaticRender_MessagePlaceAndDescribedByInHtml()
    {
        var model = new Model();
        var editContext = new EditContext(model);
        // Латиница: HtmlRenderer кодирует кириллицу в &#x…;, сравнивать неудобно.
        new ValidationMessageStore(editContext).Add(() => model.Name, "Required");
        await using var serviceProvider = new ServiceCollection().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(serviceProvider, NullLoggerFactory.Instance);
        Expression<Func<string>> field = () => model.Name;
        RenderFragment row = builder =>
        {
            builder.OpenComponent<JoinFormRowFor<string>>(0);
            builder.AddComponentParameter(1, nameof(JoinFormRowFor<string>.For), field);
            builder.AddComponentParameter(2, nameof(JoinFormRowFor<string>.ChildContent), (RenderFragment)(b =>
            {
                b.OpenComponent<JoinTextInput>(0);
                b.AddComponentParameter(1, nameof(JoinTextInput.Value), "");
                b.AddComponentParameter(2, nameof(JoinTextInput.ValueExpression), field);
                b.CloseComponent();
            }));
            builder.CloseComponent();
        };

        var html = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var output = await renderer.RenderComponentAsync<CascadingValue<EditContext>>(
                ParameterView.FromDictionary(new Dictionary<string, object?>
                {
                    [nameof(CascadingValue<EditContext>.Value)] = editContext,
                    [nameof(CascadingValue<EditContext>.ChildContent)] = row,
                }));
            return output.ToHtmlString();
        });

        html.ShouldContain("data-valmsg-for=\"Name\"");
        html.ShouldContain("aria-invalid=\"true\"");
        html.ShouldContain("aria-describedby=\"formrow-Name-");
        html.Split(">Required<").Length.ShouldBe(2, html);
    }

    /// <summary>
    /// Ошибка разбора числа приходит не из валидатора, а из самого поля: строка показывает её сразу, а поле
    /// становится невалидным; исправленный ввод снимает и то и другое.
    /// </summary>
    [Fact]
    public void NumberParsingError_ShownInRowAndClearedAfterFix()
    {
        using var ctx = new BunitContext();
        var model = new Model();
        var editContext = new EditContext(model);
        var cut = ctx.Render<CascadingValue<EditContext>>(p => p
            .Add(x => x.Value, editContext)
            .AddChildContent<JoinFormRowFor<int>>(r => r
                .Add(x => x.For, () => model.Number)
                .AddChildContent<JoinInputNumber<int>>(f => f
                    .Add(x => x.Value, model.Number)
                    .Add(x => x.ValueExpression, () => model.Number))));

        cut.Find("input").Change("abc");

        cut.Find("input").GetAttribute("aria-invalid").ShouldBe("true", cut.Markup);
        cut.Find(".join-form-row__message").TextContent.ShouldContain("Укажите число");

        cut.Find("input").Change("5");

        cut.Find("input").HasAttribute("aria-invalid").ShouldBeFalse(cut.Markup);
        cut.Find(".join-form-row__message").TextContent.Trim().ShouldBeEmpty();
    }

    private static IRenderedComponent<CascadingValue<EditContext>> RenderRow(
        BunitContext ctx,
        EditContext editContext,
        Expression<Func<string>> field,
        params (string Name, object Value)[] attributes)
        => ctx.Render<CascadingValue<EditContext>>(p => p
            .Add(x => x.Value, editContext)
            .AddChildContent<JoinFormRowFor<string>>(r => r
                .Add(x => x.For, field)
                .AddChildContent<JoinTextInput>(f =>
                {
                    f.Add(x => x.Value, "").Add(x => x.ValueExpression, field);
                    foreach (var (name, value) in attributes)
                    {
                        f.AddUnmatched(name, value);
                    }
                })));
}
