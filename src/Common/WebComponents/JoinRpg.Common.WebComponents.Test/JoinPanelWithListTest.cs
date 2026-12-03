using Microsoft.AspNetCore.Components;

namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// <see cref="JoinPanelWithList{TItem}"/>: форма добавления встаёт первой строкой списка,
/// заглушка пустого списка — только когда нет ни записей, ни формы, а
/// <see cref="JoinPanelWithList{TItem}.ReadOnlyReason"/> заменяет все действия одной плашкой.
/// </summary>
public class JoinPanelWithListTest
{
    private static readonly RenderFragment Header = builder => builder.AddContent(0, "Правила");

    private static readonly RenderFragment<string> Content = item => builder => builder.AddContent(0, item);

    private static readonly RenderFragment<string> Actions = item => builder =>
    {
        builder.OpenElement(0, "button");
        builder.AddAttribute(1, "class", "remove");
        builder.AddContent(2, "Удалить " + item);
        builder.CloseElement();
    };

    private static readonly RenderFragment HeaderActions = builder =>
    {
        builder.OpenElement(0, "button");
        builder.AddAttribute(1, "class", "add");
        builder.AddContent(2, "Добавить");
        builder.CloseElement();
    };

    private static readonly RenderFragment Form = builder =>
    {
        builder.OpenElement(0, "form");
        builder.CloseElement();
    };

    private static IRenderedComponent<JoinPanelWithList<string>> Render(
        BunitContext ctx,
        IReadOnlyList<string> items,
        RenderFragment? addForm = null,
        string? readOnlyReason = null)
        => ctx.Render<JoinPanelWithList<string>>(p => p
            .Add(x => x.Header, Header)
            .Add(x => x.HeaderActions, HeaderActions)
            .Add(x => x.Items, items)
            .Add(x => x.ItemContent, Content)
            .Add(x => x.ItemActions, Actions)
            .Add(x => x.AddForm, addForm)
            .Add(x => x.ReadOnlyReason, readOnlyReason));

    [Fact]
    public void WithItems_RendersRowsWithActionsAndCount()
    {
        using var ctx = new BunitContext();
        var cut = Render(ctx, ["первое", "второе"]);

        cut.FindAll("li.join-panel-with-list__item").Count.ShouldBe(2);
        cut.FindAll(".join-panel-with-list__actions button.remove").Count.ShouldBe(2);
        cut.Find(".join-panel-with-list__count").TextContent.ShouldBe("Записей: 2");
        cut.Find(".join-panel-with-list__header-actions button.add").ShouldNotBeNull();
        cut.FindAll(".join-panel-with-list__empty").ShouldBeEmpty();
    }

    [Fact]
    public void AddForm_IsFirstRow()
    {
        using var ctx = new BunitContext();
        var cut = Render(ctx, ["первое"], addForm: Form);

        var rows = cut.FindAll(".join-panel-with-list__list > li");
        rows.Count.ShouldBe(2);
        rows[0].ClassList.ShouldContain("join-panel-with-list__add-form");
        rows[0].QuerySelector("form").ShouldNotBeNull();
    }

    [Fact]
    public void NoItems_ShowsDefaultEmptyText()
    {
        using var ctx = new BunitContext();
        var cut = Render(ctx, []);

        cut.Find(".join-panel-with-list__empty").TextContent.ShouldBe("Список пуст");
    }

    [Fact]
    public void NoItemsButAddFormOpen_HidesEmptyText()
    {
        using var ctx = new BunitContext();
        var cut = Render(ctx, [], addForm: Form);

        cut.FindAll(".join-panel-with-list__empty").ShouldBeEmpty();
        cut.Find(".join-panel-with-list__add-form").ShouldNotBeNull();
    }

    [Fact]
    public void ReadOnly_ShowsReasonAndHidesAllActions()
    {
        using var ctx = new BunitContext();
        var cut = Render(ctx, ["первое"], addForm: Form, readOnlyReason: "Нужны права администратора");

        cut.Find(".join-panel-with-list__read-only").TextContent.ShouldBe("Нужны права администратора");
        cut.FindAll("li.join-panel-with-list__item").Count.ShouldBe(1);
        cut.FindAll("button").ShouldBeEmpty();
        cut.FindAll(".join-panel-with-list__add-form").ShouldBeEmpty();
    }
}
