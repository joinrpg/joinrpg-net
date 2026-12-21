using Microsoft.AspNetCore.Components;

namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// Меню <see cref="JoinDropdownButton"/> раскрывает сам браузер: пункты лежат внутри &lt;details&gt; рядом
/// с &lt;summary&gt;-кнопкой и видны только у открытого. Скрипт закрытия (lib.module.js) ищет меню по
/// классу <c>join-dropdown-button</c> у &lt;details&gt; — это его контракт с разметкой.
/// </summary>
public class JoinDropdownButtonTest
{
    private static readonly RenderFragment OneItem = b =>
    {
        b.OpenComponent<JoinMenuItem>(0);
        b.AddAttribute(1, nameof(JoinMenuItem.Href), "/badges");
        b.AddAttribute(2, nameof(JoinMenuItem.Label), "Распечатать бейджи");
        b.CloseComponent();
    };

    [Fact]
    public void Items_AreInsideDetailsAfterSummary()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinDropdownButton>(p => p
            .Add(x => x.Title, "Другие варианты печати")
            .Add(x => x.ChildContent, OneItem));

        cut.Find("details.join-dropdown-button > summary + ul a").GetAttribute("href").ShouldBe("/badges");
    }

    [Fact]
    public void VariationAndSize_AddJoinButtonModifierClasses()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinDropdownButton>(p => p
            .Add(x => x.Label, "Меню")
            .Add(x => x.Variation, VariationStyleEnum.Primary)
            .Add(x => x.Size, SizeStyleEnum.Small)
            .Add(x => x.ChildContent, OneItem));

        cut.Find("summary").ClassList.ShouldBe(
            ["join-dropdown-button__toggle", "join-button", "join-button--primary", "join-button--sm"],
            ignoreOrder: true);
    }

    [Fact]
    public void ToggleContent_ReplacesLabelAndCaret()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinDropdownButton>(p => p
            .Add(x => x.Title, "Действия")
            .Add(x => x.ToggleContent, b => b.AddContent(0, "≡"))
            .Add(x => x.ChildContent, OneItem));

        var summary = cut.Find("summary");
        summary.TextContent.ShouldContain("≡");
        summary.QuerySelector(".join-dropdown-button__label, .join-dropdown-button__caret").ShouldBeNull();
    }

    /// <summary>У кнопки из одной стрелки нет текста — имя для экранного диктора берётся из Title.</summary>
    [Fact]
    public void Title_NamesButtonWithoutText()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinDropdownButton>(p => p
            .Add(x => x.Title, "Другие варианты печати")
            .Add(x => x.ChildContent, OneItem));

        var summary = cut.Find("summary");
        summary.GetAttribute("aria-label").ShouldBe("Другие варианты печати");
        summary.HasAttribute("title").ShouldBeFalse(); // подсказка — Tooltip, не атрибут title
        summary.QuerySelector("[role=tooltip]")!.TextContent.Trim().ShouldBe("Другие варианты печати");
    }

    /// <summary>У кнопки с видимым текстом имя — сам текст, Title остаётся только подсказкой.</summary>
    [Fact]
    public void Title_WithLabel_IsOnlyTooltip()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinDropdownButton>(p => p
            .Add(x => x.Label, "Печать")
            .Add(x => x.Title, "Другие варианты печати")
            .Add(x => x.ChildContent, OneItem));

        cut.Find("summary").HasAttribute("aria-label").ShouldBeFalse();
    }

    /// <summary>С разметкой на кнопке Label не выводится, но остаётся её именем (пара «строка + разметка»).</summary>
    [Fact]
    public void ToggleContentWithLabel_LabelNamesButton()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinDropdownButton>(p => p
            .Add(x => x.Label, "Действия с заявкой")
            .Add(x => x.ToggleContent, b => b.AddContent(0, "≡"))
            .Add(x => x.ChildContent, OneItem));

        var summary = cut.Find("summary");
        summary.GetAttribute("aria-label").ShouldBe("Действия с заявкой");
        summary.TextContent.ShouldNotContain("Действия с заявкой");
    }

    /// <summary>
    /// &lt;summary&gt; браузер не отключает: неактивная кнопка помечена aria-disabled (по нему lib.module.js
    /// гасит раскрытие, а CSS — клики мышью) и убрана из обхода Tab.
    /// </summary>
    [Fact]
    public void Disabled_MarksToggleInactive()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinDropdownButton>(p => p
            .Add(x => x.Label, "Меню")
            .Add(x => x.Disabled, true)
            .Add(x => x.ChildContent, OneItem));

        var summary = cut.Find("details.join-dropdown-button > summary");
        summary.GetAttribute("aria-disabled").ShouldBe("true");
        summary.GetAttribute("tabindex").ShouldBe("-1");
    }

    [Fact]
    public void Enabled_ToggleHasNoDisabledMarkers()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinDropdownButton>(p => p
            .Add(x => x.Label, "Меню")
            .Add(x => x.ChildContent, OneItem));

        var summary = cut.Find("summary");
        summary.HasAttribute("aria-disabled").ShouldBeFalse();
        summary.HasAttribute("tabindex").ShouldBeFalse();
    }

    [Fact]
    public void AdditionalAttributes_GoToDetails_ClassIsAppended()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinDropdownButton>(p => p
            .Add(x => x.Label, "Меню")
            .Add(x => x.Split, true)
            .Add(x => x.ChildContent, OneItem)
            .AddUnmatched("class", "my-menu")
            .AddUnmatched("data-test", "menu"));

        var details = cut.Find("details");
        details.ClassList.ShouldBe(["join-dropdown-button", "join-dropdown-button--split", "my-menu"], ignoreOrder: true);
        details.GetAttribute("data-test").ShouldBe("menu");
    }

    [Fact]
    public void AlignRight_PinsMenuToRightEdge()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinDropdownButton>(p => p
            .Add(x => x.Label, "Меню")
            .Add(x => x.AlignRight, true)
            .Add(x => x.ChildContent, OneItem));

        cut.Find("ul").ClassList.ShouldContain("join-dropdown-button__menu--right");
    }
}
