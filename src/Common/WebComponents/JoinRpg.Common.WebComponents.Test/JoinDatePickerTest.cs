using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace JoinRpg.Common.WebComponents.Test;

public class JoinDatePickerTest
{
    private sealed class FormModel
    {
        public DateOnly? OperationDate { get; set; }
    }

    [Fact]
    public void RendersDateInputWithNameValueMinMax()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinDatePicker>(p => p
            .Add(x => x.Name, "OperationDate")
            .Add(x => x.Value, new DateOnly(2026, 1, 15))
            .Add(x => x.Min, new DateOnly(2026, 1, 1))
            .Add(x => x.Max, new DateOnly(2026, 12, 31)));

        var input = cut.Find("input");
        input.GetAttribute("type").ShouldBe("date");
        input.GetAttribute("name").ShouldBe("OperationDate");
        input.GetAttribute("value").ShouldBe("2026-01-15");
        input.GetAttribute("min").ShouldBe("2026-01-01");
        input.GetAttribute("max").ShouldBe("2026-12-31");
    }

    [Fact]
    public void Change_ValidDate_InvokesValueChangedWithParsedDate()
    {
        using var ctx = new BunitContext();
        DateOnly? captured = null;
        var cut = ctx.Render<JoinDatePicker>(p => p
            .Add(x => x.Name, "OperationDate")
            .Add(x => x.ValueChanged, v => captured = v));

        cut.Find("input").Change("2026-01-15");

        captured.ShouldBe(new DateOnly(2026, 1, 15));
    }

    [Fact]
    public void Change_EmptyValue_InvokesValueChangedWithNull()
    {
        using var ctx = new BunitContext();
        DateOnly? captured = new DateOnly(2026, 1, 15);
        var cut = ctx.Render<JoinDatePicker>(p => p
            .Add(x => x.Name, "OperationDate")
            .Add(x => x.Value, new DateOnly(2026, 1, 15))
            .Add(x => x.ValueChanged, v => captured = v));

        cut.Find("input").Change("");

        captured.ShouldBeNull();
    }

    /// <summary>
    /// Оформление поля — в scoped CSS компонента, опора на Bootstrap (class="form-control")
    /// запрещена: без Bootstrap CSS поле должно выглядеть так же.
    /// </summary>
    [Fact]
    public void Input_DoesNotUseBootstrapFormControlClass()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinDatePicker>(p => p.Add(x => x.Name, "OperationDate"));

        var input = cut.Find("input");
        input.ClassList.ShouldBe(["join-input", "join-date-picker"], ignoreOrder: true);
        input.HasAttribute("style").ShouldBeFalse();
    }

    /// <summary>
    /// В <c>EditForm</c> валидация перерисовывает сообщение об ошибке и состояние кнопки по событию
    /// <c>OnFieldChanged</c>. Без уведомления ввод даты не гасит ошибку — выглядит как «валидация
    /// не отпускает, хотя дату ввёл».
    /// </summary>
    [Fact]
    public void Change_NotifiesEditContextThatFieldChanged()
    {
        using var ctx = new BunitContext();
        var model = new FormModel();
        var editContext = new EditContext(model);
        var changedFields = new List<string>();
        editContext.OnFieldChanged += (_, args) => changedFields.Add(args.FieldIdentifier.FieldName);

        var cut = ctx.Render<JoinDatePicker>(p => p
            .AddCascadingValue(editContext)
            .Add(x => x.Name, nameof(FormModel.OperationDate))
            .Add(x => x.Value, model.OperationDate)
            .Add(x => x.ValueChanged, v => model.OperationDate = v)
            .Add(x => x.ValueExpression, () => model.OperationDate));

        cut.Find("input").Change("2026-05-01");

        model.OperationDate.ShouldBe(new DateOnly(2026, 5, 1));
        changedFields.ShouldBe([nameof(FormModel.OperationDate)]);
    }

    /// <summary>Прочие атрибуты доходят до input.</summary>
    [Fact]
    public void AdditionalAttributes_AreRenderedOnInput()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinDatePicker>(p => p
            .AddUnmatched("id", "operation-date")
            .AddUnmatched("step", "7")
            .AddUnmatched("aria-describedby", "operation-date-hint"));

        var input = cut.Find("input");
        input.Id.ShouldBe("operation-date");
        input.GetAttribute("step").ShouldBe("7");
        input.GetAttribute("aria-describedby").ShouldBe("operation-date-hint");
    }

    /// <summary>Явный id используется подписью строки формы.</summary>
    [Fact]
    public void ExplicitId_IsUsedByFormRowLabel()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinFormRow>(p => p
            .Add(x => x.Label, "Дата")
            .AddChildContent<JoinDatePicker>(f => f.AddUnmatched("id", "operation-date")));

        cut.Find("label").GetAttribute("for").ShouldBe("operation-date");
        cut.Find("input").Id.ShouldBe("operation-date");
    }

    /// <summary>Без Name и без формы имя поля — имя свойства из привязки.</summary>
    [Fact]
    public void WithoutName_NameIsDerivedFromValueExpression()
    {
        using var ctx = new BunitContext();
        var model = new FormModel();
        var cut = ctx.Render<JoinDatePicker>(p => p
            .Add(x => x.Value, model.OperationDate)
            .Add(x => x.ValueExpression, () => model.OperationDate));

        cut.Find("input").GetAttribute("name").ShouldBe(nameof(FormModel.OperationDate));
    }

    /// <summary>Внутри интерактивной JoinEditForm производное имя получает префикс FormName.</summary>
    [Fact]
    public void InJoinEditForm_NameIsPrefixed()
    {
        using var ctx = new BunitContext();
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        var model = new FormModel();
        var cut = ctx.Render<JoinEditForm>(p => p
            .Add(x => x.FormName, "Payment")
            .Add(x => x.EditContext, new EditContext(model))
            .AddChildContent<JoinDatePicker>(f => f
                .Add(x => x.Value, model.OperationDate)
                .Add(x => x.ValueExpression, () => model.OperationDate)));

        cut.Find("input").GetAttribute("name").ShouldBe("Payment.OperationDate");
    }

    /// <summary>Модель как у страницы: свойство компонента под [SupplyParameterFromForm].</summary>
    private FormModel Input { get; } = new();

    /// <summary>В статической JoinEditForm имя — полный путь привязки, иначе биндер не свяжет поле.</summary>
    [Fact]
    public void InStaticJoinEditForm_NameIsBindingPath()
    {
        using var ctx = new BunitContext();
        ctx.SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        var cut = ctx.Render<JoinEditForm>(p => p
            .Add(x => x.FormName, "payment")
            .Add(x => x.Static, true)
            .Add(x => x.EditContext, new EditContext(Input))
            .AddChildContent<JoinDatePicker>(f => f
                .Add(x => x.Value, Input.OperationDate)
                .Add(x => x.ValueExpression, () => Input.OperationDate)));

        cut.Find("input").GetAttribute("name").ShouldBe("Input.OperationDate");
    }

    /// <summary>Явный Name побеждает и имя из привязки, и префикс формы.</summary>
    [Fact]
    public void ExplicitName_WinsOverExpressionAndScope()
    {
        using var ctx = new BunitContext();
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        var model = new FormModel();
        var cut = ctx.Render<JoinEditForm>(p => p
            .Add(x => x.FormName, "Payment")
            .Add(x => x.EditContext, new EditContext(model))
            .AddChildContent<JoinDatePicker>(f => f
                .Add(x => x.Name, "Custom.Date")
                .Add(x => x.ValueExpression, () => model.OperationDate)));

        cut.Find("input").GetAttribute("name").ShouldBe("Custom.Date");
    }

    /// <summary>
    /// Старое имя оставлено на один выпуск (TwilightRandom рендерит его через &lt;component type=…&gt;
    /// с param-Name и param-Value) и рендерит то же, что JoinDatePicker.
    /// </summary>
    [Fact]
    public void ObsoleteJoinRpgDatePicker_RendersAsJoinDatePicker()
    {
        using var ctx = new BunitContext();
#pragma warning disable CS0618 // старое имя проверяется намеренно
        var old = ctx.Render<JoinRpgDatePicker>(p => p
            .Add(x => x.Name, "OperationDate")
            .Add(x => x.Value, new DateOnly(2026, 1, 15)));
#pragma warning restore CS0618
        var current = ctx.Render<JoinDatePicker>(p => p
            .Add(x => x.Name, "OperationDate")
            .Add(x => x.Value, new DateOnly(2026, 1, 15)));

        old.MarkupMatches(current.Markup);
    }
}
