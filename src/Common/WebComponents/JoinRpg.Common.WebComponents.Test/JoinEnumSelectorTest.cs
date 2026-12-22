using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace JoinRpg.Common.WebComponents.Test;

public class JoinEnumSelectorTest
{
    public enum Fruit
    {
        [Display(Name = "Яблоко")]
        Apple,
        [Display(Name = "Груша")]
        Pear,
    }

    private sealed class FormModel
    {
        public Fruit Fruit { get; set; }
    }

    private static string[] SelectedOptions(IRenderedComponent<JoinEnumSelector<Fruit>> cut)
        => [.. cut.FindAll("option").Where(o => o.HasAttribute("selected")).Select(o => o.TextContent)];

    // Без отметки selected браузер показывает первый пункт — и выбранное не первым значение выглядит сброшенным.
    [Fact]
    public void Value_IsMarkedSelected()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinEnumSelector<Fruit>>(p => p.Add(x => x.Value, Fruit.Pear));

        SelectedOptions(cut).ShouldBe(["Груша"]);
    }

    /// <summary>Родитель поменял значение (сброс формы, подстановка) — список показывает новое.</summary>
    [Fact]
    public void ValueChangedOutside_UpdatesSelectedOption()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinEnumSelector<Fruit>>(p => p.Add(x => x.Value, Fruit.Pear));

        cut.Render(p => p.Add(x => x.Value, Fruit.Apple));

        SelectedOptions(cut).ShouldBe(["Яблоко"]);
        // Атрибут selected не переключает пункт, который пользователь уже выбирал руками; value на select
        // Blazor ставит DOM-свойством — оно переключает всегда.
        cut.Find("select").GetAttribute("value").ShouldBe(nameof(Fruit.Apple));
    }

    /// <summary>
    /// #6533: имя поля вычислялось из выражения, но в разметку шёл параметр <c>Name</c> — без явного имени
    /// у <c>&lt;select&gt;</c> не было <c>name</c>, и обычная форма поле не постила.
    /// </summary>
    [Fact]
    public void WithExpression_RendersFieldName()
    {
        using var ctx = new BunitContext();
        var model = new FormModel();
        var cut = ctx.Render<JoinEnumSelector<Fruit>>(p => p
            .Add(x => x.Value, model.Fruit)
            .Add(x => x.ValueExpression, () => model.Fruit));

        cut.Find("select").GetAttribute("name").ShouldBe("Fruit");
    }

    /// <summary>Внутри <see cref="JoinEditForm"/> производное имя получает префикс <c>FormName</c>.</summary>
    [Fact]
    public void WithExpressionInJoinEditForm_RendersPrefixedName()
    {
        using var ctx = new BunitContext();
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        var model = new FormModel();
        var cut = ctx.Render<JoinEditForm>(p => p
            .Add(x => x.FormName, "Order")
            .Add(x => x.EditContext, new EditContext(model))
            .AddChildContent<JoinEnumSelector<Fruit>>(f => f
                .Add(x => x.Value, model.Fruit)
                .Add(x => x.ValueExpression, () => model.Fruit)));

        cut.Find("select").GetAttribute("name").ShouldBe("Order.Fruit");
    }

    [Fact]
    public void ExplicitName_WinsOverExpression()
    {
        using var ctx = new BunitContext();
        var model = new FormModel();
        var cut = ctx.Render<JoinEnumSelector<Fruit>>(p => p
            .Add(x => x.Value, model.Fruit)
            .Add(x => x.ValueExpression, () => model.Fruit)
            .Add(x => x.Name, "Basket.Fruit"));

        cut.Find("select").GetAttribute("name").ShouldBe("Basket.Fruit");
    }

    /// <summary>
    /// #6533: без выражения <c>FieldIdentifier</c> пуст, и уведомление <c>EditContext</c> бросало
    /// <see cref="ArgumentNullException"/> — выбор пункта в форме ронял компонент.
    /// </summary>
    [Fact]
    public void WithoutExpression_DoesNotThrowAndDoesNotNotify()
    {
        using var ctx = new BunitContext();
        var editContext = new EditContext(new FormModel());
        var notifications = 0;
        editContext.OnFieldChanged += (_, _) => notifications++;
        Fruit? selected = null;

        var cut = ctx.Render<JoinEnumSelector<Fruit>>(p => p
            .AddCascadingValue(editContext)
            .Add(x => x.Value, Fruit.Apple)
            .Add(x => x.ValueChanged, v => selected = v));

        cut.Find("select").Change("Pear");

        selected.ShouldBe(Fruit.Pear);
        notifications.ShouldBe(0);
    }

    /// <summary>Валидация формы перерисовывается по <c>OnFieldChanged</c> — выбор должен его порождать.</summary>
    [Fact]
    public void WithExpression_NotifiesEditContext()
    {
        using var ctx = new BunitContext();
        var model = new FormModel();
        var editContext = new EditContext(model);
        var changedFields = new List<string>();
        editContext.OnFieldChanged += (_, args) => changedFields.Add(args.FieldIdentifier.FieldName);

        var cut = ctx.Render<JoinEnumSelector<Fruit>>(p => p
            .AddCascadingValue(editContext)
            .Add(x => x.Value, model.Fruit)
            .Add(x => x.ValueExpression, () => model.Fruit)
            .Add(x => x.ValueChanged, v => model.Fruit = v));

        cut.Find("select").Change("Pear");

        model.Fruit.ShouldBe(Fruit.Pear);
        changedFields.ShouldBe([nameof(FormModel.Fruit)]);
    }

    /// <summary>Родитель подменил модель формы — уведомление уходит о поле новой модели.</summary>
    [Fact]
    public void ExpressionReplaced_NotifiesAboutNewModel()
    {
        using var ctx = new BunitContext();
        var oldModel = new FormModel();
        var newModel = new FormModel();
        var editContext = new EditContext(newModel);
        var changedModels = new List<object>();
        editContext.OnFieldChanged += (_, args) => changedModels.Add(args.FieldIdentifier.Model);

        var cut = ctx.Render<JoinEnumSelector<Fruit>>(p => p
            .AddCascadingValue(editContext)
            .Add(x => x.Value, oldModel.Fruit)
            .Add(x => x.ValueExpression, () => oldModel.Fruit));
        cut.Render(p => p
            .Add(x => x.Value, newModel.Fruit)
            .Add(x => x.ValueExpression, () => newModel.Fruit));

        cut.Find("select").Change("Pear");

        changedModels.ShouldHaveSingleItem().ShouldBeSameAs(newModel);
    }

    /// <summary>Прочие атрибуты попадают на сам &lt;select&gt;, а переданный class дописывается к собственному.</summary>
    [Fact]
    public void AdditionalAttributes_RenderedOnSelectAndClassAppended()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinEnumSelector<Fruit>>(p => p
            .Add(x => x.Value, Fruit.Apple)
            .AddUnmatched("id", "fruit")
            .AddUnmatched("data-test", "1")
            .AddUnmatched("class", "wide"));

        var select = cut.Find("select");
        select.Id.ShouldBe("fruit");
        select.GetAttribute("data-test").ShouldBe("1");
        select.ClassList.ShouldBe(["join-enum-selector", "wide"], ignoreOrder: true);
    }

    /// <summary>Явный id поля внутри JoinFormRowFor — подпись ссылается на него.</summary>
    [Fact]
    public void ExplicitIdInJoinFormRowFor_LabelPointsToIt()
    {
        using var ctx = new BunitContext();
        var model = new FormModel();
        var cut = ctx.Render<JoinFormRowFor<Fruit>>(p => p
            .Add(x => x.For, () => model.Fruit)
            .AddChildContent<JoinEnumSelector<Fruit>>(f => f
                .Add(x => x.Value, model.Fruit)
                .AddUnmatched("id", "fruit")));

        cut.Find("label").GetAttribute("for").ShouldBe("fruit");
        cut.Find("select").Id.ShouldBe("fruit");
    }

    [Fact]
    public void Disabled_RendersDisabledAttribute()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinEnumSelector<Fruit>>(p => p
            .Add(x => x.Value, Fruit.Apple)
            .Add(x => x.Disabled, true));

        cut.Find("select").HasAttribute("disabled").ShouldBeTrue();
    }

    [Fact]
    public void NotDisabled_HasNoDisabledAttribute()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinEnumSelector<Fruit>>(p => p.Add(x => x.Value, Fruit.Apple));

        cut.Find("select").HasAttribute("disabled").ShouldBeFalse();
    }
}
