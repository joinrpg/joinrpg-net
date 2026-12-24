using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace JoinRpg.Common.WebComponents.Test;

public class JoinTimePickerTest
{
    private sealed class FormModel
    {
        public TimeOnly? StartTime { get; set; }
    }

    [Fact]
    public void RendersTimeInputWithNameValue()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinTimePicker>(p => p
            .Add(x => x.Name, "StartTime")
            .Add(x => x.Value, new TimeOnly(9, 5)));

        var input = cut.Find("input");
        input.GetAttribute("type").ShouldBe("time");
        input.GetAttribute("name").ShouldBe("StartTime");
        input.GetAttribute("value").ShouldBe("09:05");
    }

    [Theory]
    [InlineData("10:30")]
    [InlineData("10:30:00")]
    public void Change_ValidTime_InvokesValueChangedWithParsedTime(string value)
    {
        using var ctx = new BunitContext();
        TimeOnly? captured = null;
        var cut = ctx.Render<JoinTimePicker>(p => p
            .Add(x => x.Name, "StartTime")
            .Add(x => x.ValueChanged, v => captured = v));

        cut.Find("input").Change(value);

        captured.ShouldBe(new TimeOnly(10, 30));
    }

    [Fact]
    public void Change_EmptyValue_InvokesValueChangedWithNull()
    {
        using var ctx = new BunitContext();
        TimeOnly? captured = new TimeOnly(10, 30);
        var cut = ctx.Render<JoinTimePicker>(p => p
            .Add(x => x.Name, "StartTime")
            .Add(x => x.Value, new TimeOnly(10, 30))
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
        var cut = ctx.Render<JoinTimePicker>(p => p.Add(x => x.Name, "StartTime"));

        var input = cut.Find("input");
        input.ClassList.ShouldBe(["join-input", "join-time-picker"], ignoreOrder: true);
        input.HasAttribute("style").ShouldBeFalse();
    }

    /// <summary>
    /// В <c>EditForm</c> валидация перерисовывает сообщение об ошибке и состояние кнопки по событию
    /// <c>OnFieldChanged</c>. Без уведомления ввод времени не гасит ошибку — выглядит как «валидация
    /// не отпускает, хотя время ввёл».
    /// </summary>
    [Fact]
    public void Change_NotifiesEditContextThatFieldChanged()
    {
        using var ctx = new BunitContext();
        var model = new FormModel();
        var editContext = new EditContext(model);
        var changedFields = new List<string>();
        editContext.OnFieldChanged += (_, args) => changedFields.Add(args.FieldIdentifier.FieldName);

        var cut = ctx.Render<JoinTimePicker>(p => p
            .AddCascadingValue(editContext)
            .Add(x => x.Name, nameof(FormModel.StartTime))
            .Add(x => x.Value, model.StartTime)
            .Add(x => x.ValueChanged, v => model.StartTime = v)
            .Add(x => x.ValueExpression, () => model.StartTime));

        cut.Find("input").Change("10:30");

        model.StartTime.ShouldBe(new TimeOnly(10, 30));
        changedFields.ShouldBe([nameof(FormModel.StartTime)]);
    }

    /// <summary>Прочие атрибуты (в том числе step для секунд) доходят до input.</summary>
    [Fact]
    public void AdditionalAttributes_AreRenderedOnInput()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinTimePicker>(p => p
            .AddUnmatched("id", "start-time")
            .AddUnmatched("step", "1")
            .AddUnmatched("aria-describedby", "start-time-hint"));

        var input = cut.Find("input");
        input.Id.ShouldBe("start-time");
        input.GetAttribute("step").ShouldBe("1");
        input.GetAttribute("aria-describedby").ShouldBe("start-time-hint");
    }

    /// <summary>С step меньше минуты выбранные секунды не пропадают из поля после перерисовки.</summary>
    [Fact]
    public void ValueWithSeconds_RendersSeconds()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinTimePicker>(p => p
            .Add(x => x.Value, new TimeOnly(10, 30, 15))
            .AddUnmatched("step", "1"));

        cut.Find("input").GetAttribute("value").ShouldBe("10:30:15");
    }

    /// <summary>
    /// Поле, в котором браузер показывает секунды (шаг не кратен минуте), получает модификатор ширины
    /// <c>--seconds</c>: в ширину для HH:mm значение HH:mm:ss не помещается (#6681). Шаг, кратный минуте, —
    /// обычная ширина.
    /// </summary>
    [Theory]
    [InlineData("1", true)]
    [InlineData("30", true)]
    [InlineData("90", true)]
    [InlineData("60", false)]
    [InlineData("300", false)]
    [InlineData(null, false)]
    public void Step_SetsSecondsWidthModifier(string? step, bool expectSeconds)
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinTimePicker>(p =>
        {
            p.Add(x => x.Value, new TimeOnly(10, 0));
            if (step is not null)
            {
                p.AddUnmatched("step", step);
            }
        });

        cut.Find("input").ClassList.Contains("join-time-picker--seconds").ShouldBe(expectSeconds);
    }

    /// <summary>Значение с секундами браузер показывает и без step — поле тоже шире.</summary>
    [Fact]
    public void ValueWithSeconds_WithoutStep_SetsSecondsWidthModifier()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinTimePicker>(p => p.Add(x => x.Value, new TimeOnly(10, 30, 15)));

        cut.Find("input").ClassList.ShouldContain("join-time-picker--seconds");
    }

    /// <summary>Явный id используется подписью строки формы.</summary>
    [Fact]
    public void ExplicitId_IsUsedByFormRowLabel()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinFormRow>(p => p
            .Add(x => x.Label, "Начало")
            .AddChildContent<JoinTimePicker>(f => f.AddUnmatched("id", "start-time")));

        cut.Find("label").GetAttribute("for").ShouldBe("start-time");
        cut.Find("input").Id.ShouldBe("start-time");
    }

    /// <summary>Без Name и без формы имя поля — имя свойства из привязки.</summary>
    [Fact]
    public void WithoutName_NameIsDerivedFromValueExpression()
    {
        using var ctx = new BunitContext();
        var model = new FormModel();
        var cut = ctx.Render<JoinTimePicker>(p => p
            .Add(x => x.Value, model.StartTime)
            .Add(x => x.ValueExpression, () => model.StartTime));

        cut.Find("input").GetAttribute("name").ShouldBe(nameof(FormModel.StartTime));
    }

    /// <summary>Внутри интерактивной JoinEditForm производное имя получает префикс FormName.</summary>
    [Fact]
    public void InJoinEditForm_NameIsPrefixed()
    {
        using var ctx = new BunitContext();
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        var model = new FormModel();
        var cut = ctx.Render<JoinEditForm>(p => p
            .Add(x => x.FormName, "TimeSlots")
            .Add(x => x.EditContext, new EditContext(model))
            .AddChildContent<JoinTimePicker>(f => f
                .Add(x => x.Value, model.StartTime)
                .Add(x => x.ValueExpression, () => model.StartTime)));

        cut.Find("input").GetAttribute("name").ShouldBe("TimeSlots.StartTime");
    }
}
