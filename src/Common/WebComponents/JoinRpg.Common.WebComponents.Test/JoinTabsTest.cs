using AngleSharp.Dom;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// Контракт вкладок: содержимое создаётся при первом открытии и дальше живёт. Переключение на статической
/// странице делает скрипт пакета, здесь проверяется разметка, на которую он опирается.
/// </summary>
public class JoinTabsTest
{
    [Fact]
    public void OnlyActiveTabContentIsCreated()
    {
        using var ctx = Interactive();
        var cut = ctx.Render<ThreeTabs>();

        cut.Instance.Created.ShouldBe(["a"]);
        cut.Find("#a").HasAttribute("hidden").ShouldBeFalse();
        cut.Find("#b").HasAttribute("hidden").ShouldBeTrue();
    }

    [Fact]
    public void SwitchingCreatesContentOnce_AndKeepsItsState()
    {
        using var ctx = Interactive();
        var cut = ctx.Render<ThreeTabs>();
        cut.Find("#a .counter").Click();

        cut.Find("#b-tab").Click();
        cut.Instance.Created.ShouldBe(["a", "b"]);
        cut.Find("#a").HasAttribute("hidden").ShouldBeTrue();
        cut.Find("#b-tab").GetAttribute("aria-selected").ShouldBe("true");

        cut.Find("#a-tab").Click();
        cut.Instance.Created.ShouldBe(["a", "b"]);
        cut.Find("#a .counter").TextContent.ShouldBe("1");
    }

    [Fact]
    public void DefaultTab_IsOpened_WithoutCreatingFirst()
    {
        using var ctx = Interactive();
        var cut = ctx.Render<ThreeTabs>(p => p.Add(x => x.DefaultTabId, "c"));

        cut.Instance.Created.ShouldBe(["c"]);
    }

    [Fact]
    public void Hash_WinsOverDefaultTab()
    {
        using var ctx = Interactive();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("page#b");
        var cut = ctx.Render<ThreeTabs>(p => p.Add(x => x.DefaultTabId, "c"));

        cut.Instance.Created.ShouldBe(["b"]);
    }

    [Fact]
    public void DisabledTab_IsNotOpenedByDefault()
    {
        using var ctx = Interactive();
        var cut = ctx.Render<ThreeTabs>(p => p.Add(x => x.FirstDisabled, true));

        cut.Find("#a-tab").HasAttribute("disabled").ShouldBeTrue();
        cut.Instance.Created.ShouldBe(["b"]);
    }

    [Fact]
    public void OpenTab_IsNotSwitchedWithoutUserAction()
    {
        using var ctx = Interactive();
        var cut = ctx.Render<ThreeTabs>(p => p.Add(x => x.FirstDisabled, true));

        cut.Render(p => p.Add(x => x.FirstDisabled, false).Add(x => x.DefaultTabId, "c"));

        cut.Instance.Created.ShouldBe(["b"]);
        cut.Find("#b").HasAttribute("hidden").ShouldBeFalse();
    }

    [Fact]
    public void DisabledTabFromHash_IsNotOpenedLater()
    {
        using var ctx = Interactive();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("page#a");
        var cut = ctx.Render<ThreeTabs>(p => p.Add(x => x.FirstDisabled, true));

        cut.Render(p => p.Add(x => x.FirstDisabled, false));

        cut.Instance.Created.ShouldBe(["b"]);
    }

    [Fact]
    public void StaticPage_DoesNotSendDisabledTabContent()
    {
        using var ctx = new BunitContext();
        ctx.SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        var cut = ctx.Render<ThreeTabs>(p => p.Add(x => x.FirstDisabled, true));

        cut.Find("#a").ChildNodes.OfType<IElement>().ShouldBeEmpty();
        cut.Instance.Created.ShouldNotContain("a");
    }

    [Fact]
    public void ParameterChanges_ReachTheTabButton()
    {
        using var ctx = Interactive();
        var cut = ctx.Render<ThreeTabs>();

        cut.Render(p => p.Add(x => x.FirstLabel, "Новая подпись").Add(x => x.FirstDisabled, true));

        cut.Find("#a-tab").TextContent.ShouldBe("Новая подпись");
        cut.Find("#b").HasAttribute("hidden").ShouldBeFalse();
    }

    [Fact]
    public void RemovedActiveTab_GivesWayToFirst()
    {
        using var ctx = Interactive();
        var cut = ctx.Render<ThreeTabs>(p => p.Add(x => x.DefaultTabId, "c"));

        cut.Render(p => p.Add(x => x.WithoutLast, true));

        cut.FindAll("[role=tab]").Count.ShouldBe(2);
        cut.Find("#a").HasAttribute("hidden").ShouldBeFalse();
    }

    [Fact]
    public void PrerenderedIsland_DoesNotCreateInactiveContent_AndIsNotClickable()
    {
        using var ctx = new BunitContext();
        ctx.SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        var cut = ctx.Render<ThreeTabs>(p => p.SetAssignedRenderMode(RenderMode.InteractiveWebAssembly));

        cut.Instance.Created.ShouldBe(["a"]);
        cut.FindAll("template").ShouldBeEmpty();
        cut.FindAll("[role=tab]").ShouldAllBe(tab => tab.HasAttribute("disabled"));
    }

    [Fact]
    public void StaticPage_KeepsInactiveContentInTemplate()
    {
        using var ctx = new BunitContext();
        ctx.SetRendererInfo(new RendererInfo("Static", isInteractive: false));
        var cut = ctx.Render<ThreeTabs>();

        cut.Find(".join-tabs").HasAttribute("data-join-tabs-static").ShouldBeTrue();
        cut.FindAll("#a > template").ShouldBeEmpty();
        cut.Find("#b").Children.ShouldHaveSingleItem().LocalName.ShouldBe("template");
        cut.Find("#c").Children.ShouldHaveSingleItem().LocalName.ShouldBe("template");
        cut.Find("#b-tab").HasAttribute("disabled").ShouldBeFalse();
    }

    private static BunitContext Interactive()
    {
        var ctx = new BunitContext();
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        return ctx;
    }

    private sealed class ThreeTabs : ComponentBase
    {
        public List<string> Created { get; } = [];

        [Parameter] public string? DefaultTabId { get; set; }
        [Parameter] public string FirstLabel { get; set; } = "a";
        [Parameter] public bool FirstDisabled { get; set; }
        [Parameter] public bool WithoutLast { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<JoinTabs>(0);
            builder.AddComponentParameter(1, nameof(JoinTabs.Label), "Вкладки");
            builder.AddComponentParameter(2, nameof(JoinTabs.DefaultTabId), DefaultTabId);
            builder.AddComponentParameter(3, nameof(JoinTabs.ChildContent), (RenderFragment)(b =>
            {
                foreach (var id in WithoutLast ? new[] { "a", "b" } : ["a", "b", "c"])
                {
                    b.OpenComponent<JoinTab>(0);
                    b.SetKey(id);
                    b.AddComponentParameter(1, nameof(JoinTab.Id), id);
                    b.AddComponentParameter(2, nameof(JoinTab.Label), id == "a" ? FirstLabel : id);
                    b.AddComponentParameter(3, nameof(JoinTab.Disabled), id == "a" && FirstDisabled);
                    b.AddComponentParameter(4, nameof(JoinTab.ChildContent), (RenderFragment)(content =>
                    {
                        content.OpenComponent<Counter>(0);
                        content.AddComponentParameter(1, nameof(Counter.OnCreated), (Action)(() => Created.Add(id)));
                        content.CloseComponent();
                    }));
                    b.CloseComponent();
                }
            }));
            builder.CloseComponent();
        }
    }

    private sealed class Counter : ComponentBase
    {
        private int count;

        [Parameter] public Action OnCreated { get; set; } = null!;

        protected override void OnInitialized() => OnCreated();

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "button");
            builder.AddAttribute(1, "class", "counter");
            builder.AddAttribute(2, "onclick", EventCallback.Factory.Create(this, () => count++));
            builder.AddContent(3, count);
            builder.CloseElement();
        }
    }

    /// <summary>Вкладка в наборе — для тестов, которые рендерят каждый компонент пакета.</summary>
    internal sealed class SingleTab : ComponentBase
    {
        [Parameter(CaptureUnmatchedValues = true)]
        public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<JoinTabs>(0);
            builder.AddComponentParameter(1, nameof(JoinTabs.Label), "Вкладки");
            builder.AddComponentParameter(2, nameof(JoinTabs.ChildContent), (RenderFragment)(b =>
            {
                b.OpenComponent<JoinTab>(0);
                b.AddComponentParameter(1, nameof(JoinTab.Id), "tab");
                b.AddComponentParameter(2, nameof(JoinTab.Label), "Вкладка");
                b.AddComponentParameter(3, nameof(JoinTab.ChildContent), (RenderFragment)(c => c.AddContent(0, "содержимое")));
                b.AddMultipleAttributes(4, AdditionalAttributes);
                b.CloseComponent();
            }));
            builder.CloseComponent();
        }
    }
}
