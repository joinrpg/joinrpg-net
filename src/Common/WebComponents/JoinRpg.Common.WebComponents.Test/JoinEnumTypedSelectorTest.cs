using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace JoinRpg.Common.WebComponents.Test;

public class JoinEnumTypedSelectorTest
{
    public enum Fruit
    {
        [Display(Name = "Яблоко", Description = "Красное")]
        Apple,
        [Display(Name = "Груша")]
        Pear,
    }

    private static BunitContext CreateContext()
    {
        var ctx = new BunitContext();
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        return ctx;
    }

    [Fact]
    public void Items_AreAllEnumValues_WithDisplayNameAndDescription()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinEnumTypedSelector<Fruit>>();

        cut.FindAll(".join-typed-selector__text").Select(e => e.TextContent).ShouldBe(["Яблоко", "Груша"]);
        cut.FindAll(".join-typed-selector__subtext").Select(e => e.TextContent).ShouldBe(["Красное"]);
    }

    [Fact]
    public void Value_IsChecked()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinEnumTypedSelector<Fruit>>(p => p.Add(x => x.Value, Fruit.Pear));

        cut.Find("input[value='Pear']").HasAttribute("checked").ShouldBeTrue();
        cut.Find("input[value='Apple']").HasAttribute("checked").ShouldBeFalse();
        cut.Find(".join-typed-selector__value").TextContent.ShouldBe("Груша");
    }

    [Fact]
    public void ValueChangedByParent_MovesCheck()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinEnumTypedSelector<Fruit>>(p => p.Add(x => x.Value, Fruit.Apple));

        cut.Render(p => p.Add(x => x.Value, Fruit.Pear));

        cut.Find("input[value='Pear']").HasAttribute("checked").ShouldBeTrue();
        cut.Find("input[value='Apple']").HasAttribute("checked").ShouldBeFalse();
    }

    [Fact]
    public void Picking_RaisesValueChanged()
    {
        using var ctx = CreateContext();
        Fruit? picked = null;
        var cut = ctx.Render<JoinEnumTypedSelector<Fruit>>(p => p
            .Add(x => x.Value, Fruit.Apple)
            .Add(x => x.ValueChanged, (Fruit value) => picked = value));

        cut.Find("input[value='Pear']").Change(true);

        picked.ShouldBe(Fruit.Pear);
    }

    [Fact]
    public void AdditionalAttributes_ReachTypedSelectorRoot()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinEnumTypedSelector<Fruit>>(p => p
            .Add(x => x.Value, Fruit.Apple)
            .AddUnmatched("id", "fruit")
            .AddUnmatched("data-test", "consumer")
            .AddUnmatched("class", "consumer-class"));

        var root = cut.Find("details");
        root.Id.ShouldBe("fruit");
        root.GetAttribute("data-test").ShouldBe("consumer");
        root.ClassList.ShouldContain("join-typed-selector");
        root.ClassList.ShouldContain("consumer-class");
    }

    [Fact]
    public void Disabled_DisablesItems()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinEnumTypedSelector<Fruit>>(p => p
            .Add(x => x.Value, Fruit.Apple)
            .Add(x => x.Disabled, true));

        cut.FindAll("input[type='radio']").ShouldAllBe(input => input.HasAttribute("disabled"));
        cut.Find("summary").GetAttribute("aria-disabled").ShouldBe("true");
    }

    [Fact]
    public void NotDisabled_ItemsEnabled()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinEnumTypedSelector<Fruit>>(p => p.Add(x => x.Value, Fruit.Apple));

        cut.FindAll("input[type='radio']").ShouldAllBe(input => !input.HasAttribute("disabled"));
    }

    private sealed class Model
    {
        public Fruit Fruit { get; set; }
    }

    // Внутри EditForm поле ведёт себя как остальные поля ввода пакета: имя из привязки и уведомление формы.
    [Fact]
    public void InEditForm_NamedFromBinding_AndNotifiesFieldChanged()
    {
        using var ctx = CreateContext();
        var model = new Model();
        var editContext = new EditContext(model);
        FieldIdentifier? changed = null;
        editContext.OnFieldChanged += (_, args) => changed = args.FieldIdentifier;

        var cut = ctx.Render<CascadingValue<EditContext>>(p => p
            .Add(x => x.Value, editContext)
            .AddChildContent<JoinEnumTypedSelector<Fruit>>(s => s
                .Add(x => x.Value, model.Fruit)
                .Add(x => x.ValueChanged, (Fruit value) => model.Fruit = value)
                .Add(x => x.ValueExpression, () => model.Fruit)));

        cut.Find("input[value='Pear']").GetAttribute("name").ShouldBe(nameof(Model.Fruit));

        cut.Find("input[value='Pear']").Change(true);

        model.Fruit.ShouldBe(Fruit.Pear);
        changed.ShouldBe(FieldIdentifier.Create(() => model.Fruit));
    }
}
