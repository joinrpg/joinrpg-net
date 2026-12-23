using AngleSharp.Dom;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// Выбор часового пояса: значение — IANA-идентификатор, пустой пункт только пока пояс не выбран (сбросить нельзя),
/// имя поля — из привязки с учётом формы.
/// </summary>
public class JoinTimeZoneSelectorTest
{
    private const string Moscow = "Europe/Moscow";

    private sealed class Model
    {
        public string? TimeZoneId { get; set; }
    }

    private static BunitContext CreateContext(bool interactive = true)
    {
        var ctx = new BunitContext();
        ctx.SetRendererInfo(new RendererInfo(interactive ? "WebAssembly" : "Static", isInteractive: interactive));
        return ctx;
    }

    private static IElement[] Radios<TComponent>(IRenderedComponent<TComponent> cut) where TComponent : IComponent
        => [.. cut.FindAll(".join-typed-selector__list input[type=radio]")];

    private static IElement Radio<TComponent>(IRenderedComponent<TComponent> cut, string value) where TComponent : IComponent
        => cut.Find($".join-typed-selector__list input[value='{value}']");

    [Fact]
    public void Value_IsChecked_WithoutEmptyItem()
    {
        using var ctx = CreateContext();

        var cut = ctx.Render<JoinTimeZoneSelector>(p => p.Add(x => x.Value, Moscow));

        Radio(cut, Moscow).HasAttribute("checked").ShouldBeTrue();
        Radios(cut).Count(r => r.HasAttribute("checked")).ShouldBe(1);
        // Выбранный пояс не сбросить: пустого пункта нет.
        cut.FindAll(".join-typed-selector__list input[value='']").ShouldBeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void NoValue_ShowsCheckedEmptyItem_AndNothingElseChecked(string? value)
    {
        using var ctx = CreateContext();

        var cut = ctx.Render<JoinTimeZoneSelector>(p => p.Add(x => x.Value, value));

        Radio(cut, "").HasAttribute("checked").ShouldBeTrue();
        Radios(cut).Count(r => r.HasAttribute("checked")).ShouldBe(1);
        cut.Find(".join-typed-selector__value").TextContent.ShouldBe("(не выбран)");
    }

    /// <summary>Смена Value снаружи (например, модель догрузилась) отражается в списке.</summary>
    [Fact]
    public void ValueChangedOutside_Reflected()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinTimeZoneSelector>(p => p.Add(x => x.Value, Moscow));

        cut.Render(p => p.Add(x => x.Value, null));
        Radio(cut, "").HasAttribute("checked").ShouldBeTrue();

        cut.Render(p => p.Add(x => x.Value, "Mars/Olympus_Mons"));
        Radio(cut, "Mars/Olympus_Mons").HasAttribute("checked").ShouldBeTrue();
        cut.FindAll(".join-typed-selector__list input[value='']").ShouldBeEmpty();
    }

    [Fact]
    public void EmptyText_Overridable()
    {
        using var ctx = CreateContext();

        var cut = ctx.Render<JoinTimeZoneSelector>(p => p.Add(x => x.EmptyText, "(выберите пояс)"));

        cut.Find(".join-typed-selector__value").TextContent.ShouldBe("(выберите пояс)");
    }

    /// <summary>Пояс, которого нет в системном списке, не теряется молча — он добавлен и остаётся выбранным.</summary>
    [Fact]
    public void UnknownZone_AddedAndChecked()
    {
        using var ctx = CreateContext();

        var cut = ctx.Render<JoinTimeZoneSelector>(p => p.Add(x => x.Value, "Mars/Olympus_Mons"));

        Radio(cut, "Mars/Olympus_Mons").HasAttribute("checked").ShouldBeTrue();
    }

    [Fact]
    public void Pick_InvokesValueChanged_AndNotifiesEditContext()
    {
        using var ctx = CreateContext();
        var model = new Model();
        var editContext = new EditContext(model);
        FieldIdentifier? changed = null;
        editContext.OnFieldChanged += (_, args) => changed = args.FieldIdentifier;

        var cut = ctx.Render<CascadingValue<EditContext>>(p => p
            .Add(x => x.Value, editContext)
            .AddChildContent<JoinTimeZoneSelector>(s => s
                .Add(x => x.Value, model.TimeZoneId)
                .Add(x => x.ValueChanged, (string? value) => model.TimeZoneId = value)
                .Add(x => x.ValueExpression, () => model.TimeZoneId)));

        Radio(cut, Moscow).Change(true);

        model.TimeZoneId.ShouldBe(Moscow);
        changed.ShouldBe(FieldIdentifier.Create(() => model.TimeZoneId));
    }

    [Fact]
    public void WithoutValueExpression_PickWorks_AndDoesNotNotifyEditContext()
    {
        using var ctx = CreateContext();
        var editContext = new EditContext(new Model());
        var notifications = 0;
        editContext.OnFieldChanged += (_, _) => notifications++;
        string? picked = null;

        var cut = ctx.Render<CascadingValue<EditContext>>(p => p
            .Add(x => x.Value, editContext)
            .AddChildContent<JoinTimeZoneSelector>(s => s.Add(x => x.ValueChanged, (string? value) => picked = value)));

        Radio(cut, Moscow).Change(true);

        picked.ShouldBe(Moscow);
        notifications.ShouldBe(0);
    }

    [Fact]
    public void ValueExpression_GivesName()
    {
        using var ctx = CreateContext();
        var model = new Model();

        var cut = ctx.Render<JoinTimeZoneSelector>(p => p.Add(x => x.ValueExpression, () => model.TimeZoneId));

        Radio(cut, Moscow).GetAttribute("name").ShouldBe(nameof(Model.TimeZoneId));
    }

    /// <summary>Внутри JoinEditForm производное имя поля получает префикс FormName.</summary>
    [Fact]
    public void ValueExpression_InJoinEditForm_NameScoped()
    {
        using var ctx = CreateContext();
        var model = new Model();

        var cut = ctx.Render<JoinEditForm>(p => p
            .Add(x => x.FormName, "Settings")
            .Add(x => x.EditContext, new EditContext(model))
            .AddChildContent<JoinTimeZoneSelector>(s => s.Add(x => x.ValueExpression, () => model.TimeZoneId)));

        Radio(cut, Moscow).GetAttribute("name").ShouldBe("Settings.TimeZoneId");
    }

    /// <summary>Модель как у страницы: свойство компонента под [SupplyParameterFromForm].</summary>
    private Model Input { get; } = new();

    /// <summary>В статической форме имя — полный путь привязки, иначе [SupplyParameterFromForm] поле не свяжет.</summary>
    [Fact]
    public void ValueExpression_InStaticForm_NameIsBindingPath()
    {
        using var ctx = CreateContext(interactive: false);

        var cut = ctx.Render<JoinEditForm>(p => p
            .Add(x => x.FormName, "settings")
            .Add(x => x.Static, true)
            .Add(x => x.EditContext, new EditContext(Input))
            .AddChildContent<JoinTimeZoneSelector>(s => s.Add(x => x.ValueExpression, () => Input.TimeZoneId)));

        Radio(cut, Moscow).GetAttribute("name").ShouldBe("Input.TimeZoneId");
    }

    [Fact]
    public void ExplicitName_WinsOverValueExpression()
    {
        using var ctx = CreateContext();
        var model = new Model();

        var cut = ctx.Render<JoinTimeZoneSelector>(p => p
            .Add(x => x.Name, "Explicit")
            .Add(x => x.ValueExpression, () => model.TimeZoneId));

        Radio(cut, Moscow).GetAttribute("name").ShouldBe("Explicit");
    }

    [Fact]
    public void Disabled_DisablesItems()
    {
        using var ctx = CreateContext();

        var cut = ctx.Render<JoinTimeZoneSelector>(p => p
            .Add(x => x.Value, Moscow)
            .Add(x => x.Disabled, true));

        Radios(cut).ShouldAllBe(r => r.HasAttribute("disabled"));
        cut.Find(".join-typed-selector__toggle").GetAttribute("aria-disabled").ShouldBe("true");
    }

    [Fact]
    public void AdditionalAttributes_OnRoot_ClassAppended()
    {
        using var ctx = CreateContext();

        var cut = ctx.Render<JoinTimeZoneSelector>(p => p
            .AddUnmatched("class", "consumer")
            .AddUnmatched("data-test", "x"));

        var root = cut.Find("details");
        root.ClassList.ShouldBe(["join-typed-selector", "join-time-zone-selector", "consumer"], ignoreOrder: true);
        root.GetAttribute("data-test").ShouldBe("x");
    }

    [Fact]
    public void Width_DefaultAndOverridable()
    {
        using var ctx = CreateContext();

        ctx.Render<JoinTimeZoneSelector>().Find("details").GetAttribute("style").ShouldBe("width: 26em");
        ctx.Render<JoinTimeZoneSelector>(p => p.Add(x => x.Width, "100%")).Find("details").GetAttribute("style").ShouldBe("width: 100%");
    }
}
