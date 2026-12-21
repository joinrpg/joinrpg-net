using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace JoinRpg.Common.WebComponents.Test;

public class JoinTypedDropdownButtonTest
{
    private record Item(int Id, string Label, bool Locked = false);

    private static readonly Item[] Items =
    [
        new(1, "Первый"),
        new(2, "Второй"),
    ];

    private static readonly Item[] ItemsWithLocked =
    [
        new(1, "Первый"),
        new(2, "Закрытый", Locked: true),
    ];

    private static TypedSelectListItem<int> ToListItem(Item item) =>
        TypedSelectList.CreateItem(item.Id, item.Label, Disabled: item.Locked);

    private static BunitContext CreateInteractiveContext()
    {
        var ctx = new BunitContext();
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        return ctx;
    }

    [Fact]
    public void ToLinkMode_RendersPlainLinksForEachItem()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinTypedDropdownButton<int, Item>>(p => p
            .Add(x => x.Label, "Действия")
            .Add(x => x.Items, Items)
            .Add(x => x.ToListItem, ToListItem)
            .Add(x => x.ToLink, (Item item) => $"/item/{item.Id}"));

        cut.Markup.ShouldContain("Действия");
        var links = cut.FindAll("a").Where(a => a.GetAttribute("href")!.StartsWith("/item/")).ToList();
        links.Count.ShouldBe(2);
        links[0].GetAttribute("href").ShouldBe("/item/1");
        links[1].GetAttribute("href").ShouldBe("/item/2");
    }

    [Fact]
    public void EmptyItems_RendersNothing()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinTypedDropdownButton<int, Item>>(p => p
            .Add(x => x.Label, "Действия")
            .Add(x => x.Items, [])
            .Add(x => x.ToListItem, ToListItem)
            .Add(x => x.ToLink, (Item item) => $"/item/{item.Id}"));

        cut.Markup.Trim().ShouldBeEmpty();
    }

    [Fact]
    public void NullItems_RendersLoadingMessage()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinTypedDropdownButton<int, Item>>(p => p
            .Add(x => x.Label, "Действия")
            .Add(x => x.Items, (Item[]?)null)
            .Add(x => x.ToListItem, ToListItem)
            .Add(x => x.ToLink, (Item item) => $"/item/{item.Id}"));

        cut.Markup.ShouldContain("Идет загрузка");
    }

    [Fact]
    public void OnClickMode_WithoutAutoConfirm_ClickInvokesCallbackWithSelectedItem()
    {
        using var ctx = CreateInteractiveContext();
        Item? clicked = null;
        var cut = ctx.Render<JoinTypedDropdownButton<int, Item>>(p => p
            .Add(x => x.Label, "Действия")
            .Add(x => x.Items, Items)
            .Add(x => x.ToListItem, ToListItem)
            .Add(x => x.OnClick, (Item item) => clicked = item));

        cut.FindAll("a")[1].Click();

        clicked.ShouldBe(Items[1]);
    }

    // #6539: отключённый пункт был ссылкой href="#" — клик прокручивал страницу наверх и закрывал меню.
    [Fact]
    public void DisabledItem_InOnClickMode_IsNotALinkAndDoesNotInvokeOnClick()
    {
        using var ctx = CreateInteractiveContext();
        Item? clicked = null;
        var cut = ctx.Render<JoinTypedDropdownButton<int, Item>>(p => p
            .Add(x => x.Label, "Действия")
            .Add(x => x.Items, ItemsWithLocked)
            .Add(x => x.ToListItem, ToListItem)
            .Add(x => x.OnClick, (Item item) => clicked = item));

        var locked = cut.FindAll("a").Single(a => a.TextContent == "Закрытый");
        locked.HasAttribute("href").ShouldBeFalse();
        locked.GetAttribute("aria-disabled").ShouldBe("true");
        Should.Throw<MissingEventHandlerException>(() => locked.Click());
        clicked.ShouldBeNull();

        var open = cut.FindAll("a").Single(a => a.TextContent == "Первый");
        open.HasAttribute("aria-disabled").ShouldBeFalse();
    }

    [Fact]
    public void DisabledItem_InToLinkMode_HasNoHref()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinTypedDropdownButton<int, Item>>(p => p
            .Add(x => x.Label, "Действия")
            .Add(x => x.Items, ItemsWithLocked)
            .Add(x => x.ToListItem, ToListItem)
            .Add(x => x.ToLink, (Item item) => $"/item/{item.Id}"));

        var locked = cut.FindAll("a").Single(a => a.TextContent == "Закрытый");
        locked.HasAttribute("href").ShouldBeFalse();
        locked.GetAttribute("aria-disabled").ShouldBe("true");

        cut.FindAll("a").Single(a => a.TextContent == "Первый").GetAttribute("href").ShouldBe("/item/1");
    }

    [Fact]
    public void OnClickMode_BeforeWebAssemblyLoads_AllItemsAreInactive()
    {
        using var ctx = new BunitContext();
        ctx.SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        var cut = ctx.Render<JoinTypedDropdownButton<int, Item>>(p => p
            .Add(x => x.Label, "Действия")
            .Add(x => x.Items, Items)
            .Add(x => x.ToListItem, ToListItem)
            .Add(x => x.OnClick, (Item item) => { }));

        var items = cut.FindAll(".join-dropdown-button__menu a");
        items.Count.ShouldBe(2);
        items.ShouldAllBe(a => !a.HasAttribute("href") && a.GetAttribute("aria-disabled") == "true");
    }

    [Fact]
    public void ButtonParameters_ReachDropdownButton()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinTypedDropdownButton<int, Item>>(p => p
            .Add(x => x.Label, "Действия")
            .Add(x => x.Items, Items)
            .Add(x => x.ToListItem, ToListItem)
            .Add(x => x.ToLink, (Item item) => $"/item/{item.Id}")
            .Add(x => x.Variation, VariationStyleEnum.Danger)
            .Add(x => x.Title, "Действия с заявкой")
            .Add(x => x.AlignRight, true)
            .Add(x => x.Split, true)
            .Add(x => x.Disabled, true)
            .AddUnmatched("data-test", "typed"));

        var dropdown = cut.FindComponent<JoinDropdownButton>().Instance;
        dropdown.Variation.ShouldBe(VariationStyleEnum.Danger);
        dropdown.Title.ShouldBe("Действия с заявкой");
        dropdown.AlignRight.ShouldBeTrue();
        dropdown.Split.ShouldBeTrue();
        dropdown.Disabled.ShouldBeTrue();
        cut.Find("details").GetAttribute("data-test").ShouldBe("typed");
    }

    [Fact]
    public void SettingBothToLinkAndOnClick_Throws()
    {
        using var ctx = new BunitContext();
        Should.Throw<InvalidOperationException>(() => ctx.Render<JoinTypedDropdownButton<int, Item>>(p => p
            .Add(x => x.Label, "Действия")
            .Add(x => x.Items, Items)
            .Add(x => x.ToListItem, ToListItem)
            .Add(x => x.ToLink, (Item item) => $"/item/{item.Id}")
            .Add(x => x.OnClick, (Item item) => { })));
    }

    [Fact]
    public void AutoConfirmWithToLink_Throws()
    {
        using var ctx = new BunitContext();
        Should.Throw<InvalidOperationException>(() => ctx.Render<JoinTypedDropdownButton<int, Item>>(p => p
            .Add(x => x.Label, "Действия")
            .Add(x => x.Items, Items)
            .Add(x => x.ToListItem, ToListItem)
            .Add(x => x.ToLink, (Item item) => $"/item/{item.Id}")
            .Add(x => x.AutoConfirm, true)
            .Add(x => x.AutoConfirmMessage, "Удалить {name}?")));
    }

    private static BunitContext CreateContextWithDialogSupport()
    {
        var ctx = new BunitContext();
        ctx.Services.AddSingleton<Microsoft.Extensions.Logging.ILoggerFactory>(NullLoggerFactory.Instance);
        ctx.Services.AddSingleton(typeof(Microsoft.Extensions.Logging.ILogger<>), typeof(NullLogger<>));
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));

        var joinDialogModule = ctx.JSInterop.SetupModule("./_content/JoinRpg.Common.WebComponents/component-interop.js");
        joinDialogModule.SetupVoid("showModal", _ => true);
        joinDialogModule.SetupVoid("closeModal", _ => true);

        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        return ctx;
    }

    [Fact]
    public async Task AutoConfirm_UserCancels_DoesNotInvokeOnClick()
    {
        using var ctx = CreateContextWithDialogSupport();
        Item? clicked = null;
        var cut = ctx.Render<JoinTypedDropdownButton<int, Item>>(p => p
            .Add(x => x.Label, "Действия")
            .Add(x => x.Items, Items)
            .Add(x => x.ToListItem, ToListItem)
            .Add(x => x.OnClick, (Item item) => clicked = item)
            .Add(x => x.AutoConfirm, true)
            .Add(x => x.AutoConfirmMessage, "Удалить {name}?"));

        cut.FindAll("a")[0].Click();

        var cancelButton = cut.FindAll("button").Single(b => b.TextContent.Contains("Отменить"));
        await cancelButton.ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
        await cut.Find("dialog").TriggerEventAsync("onclose", EventArgs.Empty);

        clicked.ShouldBeNull();
    }

    [Fact]
    public async Task AutoConfirm_UserConfirms_InvokesOnClickWithSelectedItemAndSubstitutesName()
    {
        using var ctx = CreateContextWithDialogSupport();
        Item? clicked = null;
        var cut = ctx.Render<JoinTypedDropdownButton<int, Item>>(p => p
            .Add(x => x.Label, "Действия")
            .Add(x => x.Items, Items)
            .Add(x => x.ToListItem, ToListItem)
            .Add(x => x.OnClick, (Item item) => clicked = item)
            .Add(x => x.AutoConfirm, true)
            .Add(x => x.AutoConfirmMessage, "Удалить {name}?"));

        cut.FindAll("a")[0].Click();

        cut.Markup.ShouldContain("Удалить Первый?");

        var yesButton = cut.FindAll("button").Single(b => b.TextContent.Contains("Да"));
        await yesButton.ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
        await cut.Find("dialog").TriggerEventAsync("onclose", EventArgs.Empty);

        clicked.ShouldBe(Items[0]);
    }
}
