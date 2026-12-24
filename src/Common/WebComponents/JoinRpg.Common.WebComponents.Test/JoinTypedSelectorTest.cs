using System.ComponentModel.DataAnnotations;
using AngleSharp.Dom;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace JoinRpg.Common.WebComponents.Test;

public class JoinTypedSelectorTest
{
    private record Item(int Id, string Label, string Subtext = "", string ExtraSearch = "", bool Disabled = false);

    private static readonly Item[] TwoItems =
    [
        new(1, "Первый"),
        new(2, "Второй", Disabled: true),
    ];

    /// <summary>Больше 10 пунктов — появляется поиск.</summary>
    private static readonly Item[] ManyItems =
    [
        new(1, "Алёна", Subtext: "Северный клан"),
        new(2, "Йорген", ExtraSearch: "кузнец"),
        new(3, "Борис"),
        .. Enumerable.Range(4, 9).Select(i => new Item(i, $"Персонаж {i}")),
    ];

    private static BunitContext CreateContext(bool interactive = true)
    {
        var ctx = new BunitContext();
        ctx.SetRendererInfo(new RendererInfo(interactive ? "WebAssembly" : "Static", isInteractive: interactive));
        return ctx;
    }

    private static void AddRequired(ComponentParameterCollectionBuilder<JoinTypedSelector<int, Item>> p, Item[] items)
        => p
            .Add(x => x.Items, items)
            .Add(x => x.KeySelector, (Item item) => item.Id)
            .Add(x => x.ToListItem, (Item item) => TypedSelectList.CreateItem(
                item.Id, item.Label, Subtext: item.Subtext, ExtraSearch: item.ExtraSearch, Disabled: item.Disabled));

    private static IRenderedComponent<JoinTypedSelector<int, Item>> Render(
        BunitContext ctx,
        Item[]? items = null,
        Action<ComponentParameterCollectionBuilder<JoinTypedSelector<int, Item>>>? configure = null)
        => ctx.Render<JoinTypedSelector<int, Item>>(p =>
        {
            AddRequired(p, items ?? TwoItems);
            configure?.Invoke(p);
        });

    private static IElement Input<TComponent>(IRenderedComponent<TComponent> cut, string value) where TComponent : IComponent
        => cut.Find($".join-typed-selector__list input[value='{value}']");

    private static string Summary(IRenderedComponent<JoinTypedSelector<int, Item>> cut)
        => cut.Find(".join-typed-selector__value").TextContent;

    private static string[] VisibleTexts(IRenderedComponent<JoinTypedSelector<int, Item>> cut)
        => [.. cut.FindAll(".join-typed-selector__list > li").Where(li => !li.HasAttribute("hidden")).Select(li => li.QuerySelector(".join-typed-selector__text")!.TextContent)];

    [Fact]
    public void ItemsNotLoaded_ShowsLoadingInsteadOfList()
    {
        using var ctx = CreateContext();

        var cut = ctx.Render<JoinTypedSelector<int, Item>>(p => p
            .Add(x => x.Items, null)
            .Add(x => x.KeySelector, (Item item) => item.Id)
            .Add(x => x.ToListItem, (Item item) => TypedSelectList.CreateItem(item.Id, item.Label)));

        cut.FindAll("details.join-typed-selector").ShouldBeEmpty();
        cut.Markup.ShouldContain("Идет загрузка");
    }

    /// <summary>
    /// Форма постит value пунктов как есть: это полный идентификатор, его разбирает ProjectEntityIdModelBinder.
    /// </summary>
    [Fact]
    public void SingleSelect_RendersRadiosWithNameAndKeyAsValue()
    {
        using var ctx = CreateContext();

        var cut = Render(ctx, configure: p => p.Add(x => x.Name, "TargetId"));

        var inputs = cut.FindAll(".join-typed-selector__list input");
        inputs.Select(i => i.GetAttribute("type")).ShouldAllBe(type => type == "radio");
        inputs.Select(i => i.GetAttribute("name")).ShouldAllBe(name => name == "TargetId");
        inputs.Select(i => i.GetAttribute("value")).ShouldBe(["1", "2"]);
    }

    [Fact]
    public void MultipleSelect_RendersCheckboxes()
    {
        using var ctx = CreateContext();

        var cut = Render(ctx, configure: p => p.Add(x => x.Multiple, true));

        cut.FindAll(".join-typed-selector__list input").Select(i => i.GetAttribute("type")).ShouldAllBe(type => type == "checkbox");
    }

    /// <summary>Без Name radio всё равно группируются, иначе в браузере отметились бы сразу несколько.</summary>
    [Fact]
    public void WithoutName_RadiosShareGeneratedName()
    {
        using var ctx = CreateContext();

        var names = Render(ctx).FindAll(".join-typed-selector__list input").Select(i => i.GetAttribute("name")).Distinct().ToArray();

        names.ShouldHaveSingleItem().ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public void DisabledItem_RendersDisabledInput()
    {
        using var ctx = CreateContext();

        var cut = Render(ctx);

        Input(cut, "1").HasAttribute("disabled").ShouldBeFalse();
        Input(cut, "2").HasAttribute("disabled").ShouldBeTrue();
    }

    [Fact]
    public void Values_AreCheckedAndShownOnToggle()
    {
        using var ctx = CreateContext();

        var cut = Render(ctx, configure: p => p.Add(x => x.Values, [2]));

        Input(cut, "2").HasAttribute("checked").ShouldBeTrue();
        Input(cut, "1").HasAttribute("checked").ShouldBeFalse();
        Summary(cut).ShouldBe("Второй");
    }

    /// <summary>
    /// Нативный &lt;select&gt; без пустого пункта сам выбирал первый пункт: на кнопке было видно одно, а в модели
    /// интерактивной формы — пусто, статическая же форма постила то, чего человек не выбирал.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SingleWithoutEmptyAndNothingSelected_NothingChecked(bool interactive)
    {
        using var ctx = CreateContext(interactive);

        var cut = Render(ctx, [new(1, "Первый"), new(2, "Второй")]);

        cut.FindAll(".join-typed-selector__list input[checked]").ShouldBeEmpty();
        Summary(cut).ShouldBe("(нет)");
    }

    [Fact]
    public void AllowEmpty_RendersCheckedEmptyRadioWithEmptyText()
    {
        using var ctx = CreateContext();

        var cut = Render(ctx, configure: p => p
            .Add(x => x.AllowEmpty, true)
            .Add(x => x.EmptyText, "(не выбрано)"));

        var empty = Input(cut, "");
        empty.HasAttribute("checked").ShouldBeTrue();
        Input(cut, "1").HasAttribute("checked").ShouldBeFalse();
        Summary(cut).ShouldBe("(не выбрано)");
    }

    /// <summary>У множественного выбора «пусто» — это ничего не отмечено, пустой пункт там лишний.</summary>
    [Fact]
    public void MultipleWithAllowEmpty_DoesNotRenderEmptyItem()
    {
        using var ctx = CreateContext();

        var cut = Render(ctx, configure: p => p
            .Add(x => x.Multiple, true)
            .Add(x => x.AllowEmpty, true));

        cut.FindAll(".join-typed-selector__list input[value='']").ShouldBeEmpty();
        Summary(cut).ShouldBe("(нет)");
    }

    [Fact]
    public void PickRadio_RaisesValuesAndItems()
    {
        using var ctx = CreateContext();
        int[]? values = null;
        Item[]? items = null;
        Item[] list = [new(1, "Первый"), new(2, "Второй")];
        var cut = Render(ctx, list, p => p
            .Add(x => x.AllowEmpty, true)
            .Add(x => x.ValuesChanged, (int[] v) => values = v)
            .Add(x => x.SelectedItemsChanged, (Item[] i) => items = i));

        Input(cut, "2").Change(true);

        values.ShouldBe([2]);
        items.ShouldBe([list[1]]);
        Summary(cut).ShouldBe("Второй");
    }

    [Fact]
    public void PickEmpty_RaisesEmptySelection()
    {
        using var ctx = CreateContext();
        int[]? values = null;
        var cut = Render(ctx, configure: p => p
            .Add(x => x.AllowEmpty, true)
            .Add(x => x.Values, [1])
            .Add(x => x.ValuesChanged, (int[] v) => values = v));

        Input(cut, "").Change(true);

        values.ShouldBe([]);
    }

    /// <summary>
    /// Обёртки вроде CharacterSelector слушают только SelectedItemsChanged и не возвращают выбор в Values.
    /// Второй клик не должен терять первый.
    /// </summary>
    [Fact]
    public void Multiple_ParentDoesNotFeedBack_KeepsEarlierChecks()
    {
        using var ctx = CreateContext();
        int[]? values = null;
        Item[] list = [new(1, "Первый"), new(2, "Второй"), new(3, "Третий")];
        var cut = Render(ctx, list, p => p
            .Add(x => x.Multiple, true)
            .Add(x => x.ValuesChanged, (int[] v) => values = v));

        Input(cut, "3").Change(true);
        Input(cut, "1").Change(true);

        values.ShouldBe([1, 3]);
        Summary(cut).ShouldBe("Первый, Третий");

        Input(cut, "3").Change(false);

        values.ShouldBe([1]);
    }

    [Fact]
    public void ParentPassesNewValues_Applied()
    {
        using var ctx = CreateContext();
        var cut = Render(ctx, configure: p => p.Add(x => x.Values, [1]));

        cut.Render(p => p.Add(x => x.Values, [2]));

        Input(cut, "2").HasAttribute("checked").ShouldBeTrue();
        Input(cut, "1").HasAttribute("checked").ShouldBeFalse();
    }

    /// <summary>Родитель принял выбор, а потом сам вернул прежнее значение (например, отменил правку).</summary>
    [Fact]
    public void ParentAcceptsThenResetsSelection_Applied()
    {
        using var ctx = CreateContext();
        Item[] list = [new(1, "Первый"), new(2, "Второй")];
        var cut = Render(ctx, list, p => p.Add(x => x.Values, [1]));

        Input(cut, "2").Change(true);
        cut.Render(p => p.Add(x => x.Values, [2]));
        cut.Render(p => p.Add(x => x.Values, [1]));

        Input(cut, "1").HasAttribute("checked").ShouldBeTrue();
        Input(cut, "2").HasAttribute("checked").ShouldBeFalse();
        Summary(cut).ShouldBe("Первый");
    }

    /// <summary>
    /// Выбранного пункта больше нет в списке: на кнопке «пусто», и форма должна постить пустое значение,
    /// а не ничего — как прежний &lt;select&gt; с пустым пунктом.
    /// </summary>
    [Fact]
    public void SelectedKeyMissingFromItems_EmptyItemChecked()
    {
        using var ctx = CreateContext();

        var cut = Render(ctx, [new(1, "Первый")], p => p
            .Add(x => x.AllowEmpty, true)
            .Add(x => x.Values, [42]));

        Input(cut, "").HasAttribute("checked").ShouldBeTrue();
        Summary(cut).ShouldBe("(нет)");
    }

    [Fact]
    public void ItemsReplaced_SelectionOfRemainingItemKept()
    {
        using var ctx = CreateContext();
        var cut = Render(ctx, [new(1, "Первый"), new(2, "Второй")], p => p.Add(x => x.Values, [2]));

        cut.Render(p => p.Add(x => x.Items, [new(2, "Второй"), new(3, "Третий")]));

        Input(cut, "2").HasAttribute("checked").ShouldBeTrue();
        Summary(cut).ShouldBe("Второй");
    }

    [Fact]
    public void FewItems_NoSearch()
    {
        using var ctx = CreateContext();

        var cut = Render(ctx);

        cut.FindAll(".join-typed-selector__search").ShouldBeEmpty();
        cut.FindAll("[data-search]").ShouldBeEmpty();
    }

    [Theory]
    [InlineData("алена", "Алёна")] // ё как е
    [InlineData("СЕВЕРНЫЙ", "Алёна")] // по подсказке, без учёта регистра
    [InlineData("кузнец", "Йорген")] // по дополнительным словам
    [InlineData("йорг", "Йорген")]
    [InlineData("персонаж 12", "Персонаж 12")] // каждое слово запроса
    public void Search_FiltersByTextSubtextAndExtraSearch(string query, string expected)
    {
        using var ctx = CreateContext();
        var cut = Render(ctx, ManyItems);

        cut.Find(".join-typed-selector__search").Input(query);

        VisibleTexts(cut).ShouldBe([expected]);
    }

    /// <summary>Отфильтрованные пункты остаются в разметке — выбранный не выпадает из формы.</summary>
    [Fact]
    public void Search_HidesButKeepsSelectedInForm()
    {
        using var ctx = CreateContext();
        var cut = Render(ctx, ManyItems, p => p.Add(x => x.Values, [3]));

        cut.Find(".join-typed-selector__search").Input("алена");

        var selectedItem = Input(cut, "3");
        selectedItem.HasAttribute("checked").ShouldBeTrue();
        selectedItem.Closest("li")!.HasAttribute("hidden").ShouldBeTrue();
    }

    [Fact]
    public void Search_EmptyQuery_ShowsAll()
    {
        using var ctx = CreateContext();
        var cut = Render(ctx, ManyItems);

        cut.Find(".join-typed-selector__search").Input("алена");
        cut.Find(".join-typed-selector__search").Input("");

        VisibleTexts(cut).Length.ShouldBe(ManyItems.Length);
    }

    [Fact]
    public void SearchTexts_DefaultRussian()
    {
        using var ctx = CreateContext();

        var search = Render(ctx, ManyItems).Find(".join-typed-selector__search");

        search.GetAttribute("placeholder").ShouldBe("Поиск");
        search.GetAttribute("aria-label").ShouldBe("Поиск по списку");
    }

    [Fact]
    public void SearchTexts_OverriddenByParameters()
    {
        using var ctx = CreateContext();

        var search = Render(ctx, ManyItems, p => p
            .Add(x => x.SearchPlaceholder, "Имя или ник")
            .Add(x => x.SearchLabel, "Поиск персонажа"))
            .Find(".join-typed-selector__search");

        search.GetAttribute("placeholder").ShouldBe("Имя или ник");
        search.GetAttribute("aria-label").ShouldBe("Поиск персонажа");
    }

    /// <summary>
    /// В статическом рендере фильтрует скрипт в браузере: ему нужны нормализованные строки пунктов и пометка корня.
    /// </summary>
    [Fact]
    public void Static_MarksRootAndRendersNormalizedSearchStrings()
    {
        using var ctx = CreateContext(interactive: false);

        var cut = Render(ctx, ManyItems, p => p.Add(x => x.Name, "CharacterId"));

        cut.Find("details.join-typed-selector").HasAttribute("data-join-typed-selector-static").ShouldBeTrue();
        Input(cut, "1").Closest("li")!.GetAttribute("data-search").ShouldBe("алена северныи клан");
    }

    [Fact]
    public void Interactive_RootNotMarkedStatic()
    {
        using var ctx = CreateContext();

        Render(ctx).Find("details.join-typed-selector").HasAttribute("data-join-typed-selector-static").ShouldBeFalse();
    }

    [Fact]
    public void Width_SetsInlineWidth()
    {
        using var ctx = CreateContext();

        var cut = Render(ctx, configure: p => p.Add(x => x.Width, "30em"));

        cut.Find("details.join-typed-selector").GetAttribute("style").ShouldBe("width: 30em");
    }

    [Fact]
    public void AdditionalAttributes_OnRoot_ClassAppended()
    {
        using var ctx = CreateContext();

        var root = Render(ctx, configure: p => p
            .AddUnmatched("class", "my-selector")
            .AddUnmatched("data-test", "groups")
            .AddUnmatched("style", "margin: 0")
            .Add(x => x.Width, "30em"))
            .Find("details");

        root.ClassList.ShouldBe(["join-typed-selector", "my-selector"], ignoreOrder: true);
        root.GetAttribute("data-test").ShouldBe("groups");
        root.GetAttribute("style").ShouldBe("width: 30em; margin: 0");
    }

    /// <summary>Неактивный список: пункты (и пустой, и поиск) отключены, а кнопку lib.module.js не даст раскрыть по aria-disabled.</summary>
    [Fact]
    public void Disabled_DisablesAllItemsAndToggle()
    {
        using var ctx = CreateContext();

        var cut = Render(ctx, ManyItems, p => p
            .Add(x => x.AllowEmpty, true)
            .Add(x => x.Disabled, true));

        cut.FindAll(".join-typed-selector__list input").ShouldAllBe(i => i.HasAttribute("disabled"));
        cut.Find(".join-typed-selector__search").HasAttribute("disabled").ShouldBeTrue();
        cut.Find(".join-typed-selector__toggle").GetAttribute("aria-disabled").ShouldBe("true");
    }

    [Fact]
    public void NotDisabled_ToggleHasNoAriaDisabled()
    {
        using var ctx = CreateContext();

        var cut = Render(ctx);

        cut.Find(".join-typed-selector__toggle").HasAttribute("aria-disabled").ShouldBeFalse();
    }

    /// <summary>Стандарт 3: у радиокнопок и галочек пунктов (и пустого пункта) — свой класс, а не селектор по тегу.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ItemInputs_HaveOwnClass(bool multiple)
    {
        using var ctx = CreateContext();

        var cut = Render(ctx, configure: p => p
            .Add(x => x.Multiple, multiple)
            .Add(x => x.AllowEmpty, true));

        var inputs = cut.FindAll(".join-typed-selector__list input");
        inputs.Count.ShouldBe(multiple ? 2 : 3);
        inputs.ShouldAllBe(i => i.ClassList.Contains("join-typed-selector__input"));
    }

    /// <summary>
    /// Обязательность видна диктору на самой кнопке: панель свёрнута, а у группы галочек нет aria-required.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Required_ToggleDescribedAsRequired(bool multiple)
    {
        using var ctx = CreateContext();

        var cut = Render(ctx, configure: p => p
            .Add(x => x.Multiple, multiple)
            .Add(x => x.Required, true));

        var toggle = cut.Find(".join-typed-selector__toggle");
        var descriptionId = toggle.GetAttribute("aria-describedby");
        descriptionId.ShouldNotBeNullOrEmpty();
        var description = cut.Find($"#{descriptionId}");
        description.TextContent.ShouldBe("Обязательное поле");
        description.HasAttribute("hidden").ShouldBeTrue("Текст только для диктора: на кнопке его не видно.");
    }

    [Fact]
    public void RequiredDescription_OverriddenByParameter()
    {
        using var ctx = CreateContext();

        var cut = Render(ctx, configure: p => p
            .Add(x => x.Required, true)
            .Add(x => x.RequiredDescription, "Выберите хотя бы одну группу"));

        var descriptionId = cut.Find(".join-typed-selector__toggle").GetAttribute("aria-describedby");
        cut.Find($"#{descriptionId}").TextContent.ShouldBe("Выберите хотя бы одну группу");
    }

    [Fact]
    public void RequiredOnModel_Multiple_ToggleDescribedAsRequired()
    {
        using var ctx = CreateContext();
        var model = new Model();

        var cut = Render(ctx, configure: p => p
            .Add(x => x.Multiple, true)
            .Add(x => x.ValuesExpression, () => model.RequiredGroupIds));

        cut.Find(".join-typed-selector__toggle").HasAttribute("aria-describedby").ShouldBeTrue(cut.Markup);
        cut.FindAll("[aria-required]").ShouldBeEmpty("У группы галочек aria-required в ARIA нет — только описание кнопки.");
    }

    [Fact]
    public void NotRequired_ToggleWithoutDescription()
    {
        using var ctx = CreateContext();

        var cut = Render(ctx);

        cut.Find(".join-typed-selector__toggle").HasAttribute("aria-describedby").ShouldBeFalse();
        cut.Markup.ShouldNotContain("Обязательное поле");
    }

    private sealed class Model
    {
        public int[] GroupIds { get; set; } = [];

        [Required]
        public int[] RequiredGroupIds { get; set; } = [];
    }

    [Fact]
    public void ValuesExpression_GivesName()
    {
        using var ctx = CreateContext();
        var model = new Model();

        var cut = Render(ctx, configure: p => p.Add(x => x.ValuesExpression, () => model.GroupIds));

        Input(cut, "1").GetAttribute("name").ShouldBe(nameof(Model.GroupIds));
    }

    /// <summary>Внутри JoinEditForm (область InputNameScope) производное имя поля получает префикс FormName.</summary>
    [Fact]
    public void ValuesExpression_InJoinEditForm_NameScoped()
    {
        using var ctx = CreateContext();
        var model = new Model();

        var cut = ctx.Render<JoinEditForm>(p => p
            .Add(x => x.FormName, "EditGroups")
            .Add(x => x.EditContext, new EditContext(model))
            .AddChildContent<JoinTypedSelector<int, Item>>(s =>
            {
                AddRequired(s, TwoItems);
                _ = s.Add(x => x.ValuesExpression, () => model.GroupIds);
            }));

        Input(cut, "1").GetAttribute("name").ShouldBe("EditGroups.GroupIds");
    }

    [Fact]
    public void ExplicitName_WinsOverValuesExpression()
    {
        using var ctx = CreateContext();
        var model = new Model();

        var cut = Render(ctx, configure: p => p
            .Add(x => x.Name, "Explicit")
            .Add(x => x.ValuesExpression, () => model.GroupIds));

        Input(cut, "1").GetAttribute("name").ShouldBe("Explicit");
    }

    [Fact]
    public void WithValuesExpression_PickNotifiesEditContext()
    {
        using var ctx = CreateContext();
        var model = new Model();
        var editContext = new EditContext(model);
        FieldIdentifier? changed = null;
        editContext.OnFieldChanged += (_, args) => changed = args.FieldIdentifier;

        var cut = ctx.Render<CascadingValue<EditContext>>(p => p
            .Add(x => x.Value, editContext)
            .AddChildContent<JoinTypedSelector<int, Item>>(s =>
            {
                AddRequired(s, TwoItems);
                _ = s
                    .Add(x => x.Values, model.GroupIds)
                    .Add(x => x.ValuesChanged, (int[] values) => model.GroupIds = values)
                    .Add(x => x.ValuesExpression, () => model.GroupIds);
            }));

        Input(cut, "1").Change(true);

        model.GroupIds.ShouldBe([1]);
        changed.ShouldBe(FieldIdentifier.Create(() => model.GroupIds));
    }

    [Fact]
    public void WithoutValuesExpression_PickDoesNotNotifyEditContext()
    {
        using var ctx = CreateContext();
        var editContext = new EditContext(new Model());
        var notifications = 0;
        editContext.OnFieldChanged += (_, _) => notifications++;
        int[]? values = null;

        var cut = ctx.Render<CascadingValue<EditContext>>(p => p
            .Add(x => x.Value, editContext)
            .AddChildContent<JoinTypedSelector<int, Item>>(s =>
            {
                AddRequired(s, TwoItems);
                _ = s.Add(x => x.ValuesChanged, (int[] v) => values = v);
            }));

        Input(cut, "1").Change(true);

        values.ShouldBe([1]);
        notifications.ShouldBe(0);
    }
}
