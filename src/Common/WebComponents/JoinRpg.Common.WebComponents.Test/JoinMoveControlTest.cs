using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// Размер кнопок <see cref="JoinMoveControl{TItem}"/> без явного <see cref="JoinMoveControl{TItem}.Size"/>
/// берётся из группы, в которой они стоят (#5305). Ошибку перемещения контрол показывает сам (#5735).
/// </summary>
public class JoinMoveControlTest
{
    private sealed record Item(string Id) : IMoveableListItem
    {
        public string ParentId => "parent";
        public string DisplayText => Id;
        public string Subtext => "";
    }

    private sealed class NoMoveClient : IMoveClient
    {
        public Task<string[]> MoveAfterAsync(string selfId, string parentId, string? moveAfterId)
            => throw new NotSupportedException();
    }

    private static readonly IReadOnlyList<Item> Items = [new("1"), new("2"), new("3")];

    /// <summary>Сервер, который на любое перемещение отвечает заданным порядком и запоминает запрос.</summary>
    private sealed class FixedOrderMoveClient(params string[] order) : IMoveClient
    {
        public string? MoveAfterId { get; private set; }
        public bool Called { get; private set; }

        public Task<string[]> MoveAfterAsync(string selfId, string parentId, string? moveAfterId)
        {
            Called = true;
            MoveAfterId = moveAfterId;
            return Task.FromResult(order);
        }
    }

    private static IRenderedComponent<JoinMoveControl<Item>> RenderWithCallback(
        BunitContext ctx, Item[] items, int selfIndex, List<IReadOnlyList<Item>> received)
        => ctx.Render<JoinMoveControl<Item>>(p => p
            .Add(x => x.Items, items)
            .Add(x => x.Self, items[selfIndex])
            .Add(x => x.ItemsChanged, (IReadOnlyList<Item> order) => received.Add(order)));

    private static string[] Ids(IEnumerable<Item> items) => [.. items.Select(i => i.Id)];

    private static void SetupDialogModule(BunitContext ctx)
    {
        var dialogModule = ctx.JSInterop.SetupModule("./_content/JoinRpg.Common.WebComponents/component-interop.js");
        dialogModule.SetupVoid("showModal", _ => true).SetVoidResult();
    }

    private static BunitContext CreateContext(IMoveClient? moveClient = null)
    {
        var ctx = new BunitContext();
        ctx.Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        ctx.Services.AddSingleton(moveClient ?? new NoMoveClient());
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        return ctx;
    }

    /// <summary>Классы кнопок перемещения — без кнопок диалога сортировки.</summary>
    private static string[][] MoveButtonClasses(IRenderedComponent<JoinButtonGroup> cut)
        => [.. cut.FindAll("[role=group] > button, [role=group] > .join-tooltip button")
            .Select(b => (b.GetAttribute("class") ?? "").Split(' '))];

    private static IRenderedComponent<JoinButtonGroup> RenderInGroup(BunitContext ctx, bool skipGroup, SizeStyleEnum? size)
        => ctx.Render<JoinButtonGroup>(p => p
            .Add(x => x.Size, SizeStyleEnum.Small)
            .AddChildContent<JoinMoveControl<Item>>(m => m
                .Add(x => x.Items, Items)
                .Add(x => x.Self, Items[1])
                .Add(x => x.SkipGroup, skipGroup)
                .Add(x => x.Size, size)));

    private sealed class FailingMoveClient(Exception failure) : IMoveClient
    {
        public Task<string[]> MoveAfterAsync(string selfId, string parentId, string? moveAfterId)
            => Task.FromException<string[]>(failure);
    }

    private static async Task<IRenderedComponent<JoinMoveControl<Item>>> ClickUp(BunitContext ctx)
    {
        var items = new List<Item>(Items);
        var cut = ctx.Render<JoinMoveControl<Item>>(p => p
            .Add(x => x.Items, items)
            .Add(x => x.Self, items[1]));
        await cut.Find("button[aria-label='Переместить вверх']").ClickAsync(new MouseEventArgs());
        return cut;
    }

    /// <summary>Отказ сервера (например, проект заблокирован) показывается, а нового порядка потребитель не получает (#5735).</summary>
    [Fact]
    public async Task ServerRefusal_IsShown()
    {
        using var ctx = CreateContext(new FailingMoveClient(new ServerProblemException("Проект заблокирован на время восстановления данных")));
        var received = new List<IReadOnlyList<Item>>();
        var cut = RenderWithCallback(ctx, [new("1"), new("2"), new("3")], selfIndex: 1, received);

        await cut.Find("button[aria-label='Переместить вверх']").ClickAsync(new MouseEventArgs());

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Проект заблокирован на время восстановления данных"));
        received.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Переместить вверх", null, new[] { "2", "1", "3" })]
    [InlineData("Переместить вниз", "3", new[] { "1", "3", "2" })]
    public async Task UpDown_PassesNewOrder_DoesNotChangeItems(string button, string? expectedMoveAfter, string[] serverOrder)
    {
        var client = new FixedOrderMoveClient(serverOrder);
        using var ctx = CreateContext(client);
        Item[] items = [new("1"), new("2"), new("3")];
        var received = new List<IReadOnlyList<Item>>();
        var cut = RenderWithCallback(ctx, items, selfIndex: 1, received);

        await cut.Find($"button[aria-label='{button}']").ClickAsync(new MouseEventArgs());

        client.MoveAfterId.ShouldBe(expectedMoveAfter);
        Ids(received.ShouldHaveSingleItem()).ShouldBe(serverOrder);
        Ids(items).ShouldBe(["1", "2", "3"]);
    }

    /// <summary>Сервер, который считает запросы перемещения.</summary>
    private sealed class CountingMoveClient : IMoveClient
    {
        public int Calls { get; private set; }

        public Task<string[]> MoveAfterAsync(string selfId, string parentId, string? moveAfterId)
        {
            Calls++;
            return Task.FromResult(new[] { "1", "2", "3" });
        }
    }

    /// <summary>
    /// С <see cref="JoinMoveControl{TItem}.AutoRefresh"/> страница перезагружается после перемещения: до перезагрузки
    /// кнопка остаётся в прогрессе и второй раз не нажимается. Без него прогресс снимается сам (#6688).
    /// </summary>
    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 2)]
    public async Task AutoRefresh_KeepsProgressUntilReload(bool autoRefresh, int expectedCalls)
    {
        var client = new CountingMoveClient();
        using var ctx = CreateContext(client);
        var cut = ctx.Render<JoinMoveControl<Item>>(p => p
            .Add(x => x.Items, Items)
            .Add(x => x.Self, Items[2])
            .Add(x => x.AutoRefresh, autoRefresh));

        await cut.Find("button[aria-label='Переместить вверх']").ClickAsync(new MouseEventArgs());
        await cut.Find("button[aria-label='Переместить вверх']").ClickAsync(new MouseEventArgs());

        client.Calls.ShouldBe(expectedCalls);
    }

    /// <summary>
    /// Сервер вернул не все id (или лишние и повторные): элементы не теряются и не дублируются,
    /// отсутствующие в ответе идут в конце в прежнем порядке.
    /// </summary>
    [Fact]
    public async Task PartialServerOrder_KeepsEveryItemOnce()
    {
        using var ctx = CreateContext(new FixedOrderMoveClient("3", "unknown", "1", "3"));
        Item[] items = [new("1"), new("2"), new("3"), new("4")];
        var received = new List<IReadOnlyList<Item>>();
        var cut = RenderWithCallback(ctx, items, selfIndex: 1, received);

        await cut.Find("button[aria-label='Переместить вверх']").ClickAsync(new MouseEventArgs());

        Ids(received.ShouldHaveSingleItem()).ShouldBe(["3", "1", "2", "4"]);
    }

    [Fact]
    public async Task SortDialog_PassesNewOrder()
    {
        var client = new FixedOrderMoveClient("1", "3", "2");
        using var ctx = CreateContext(client);
        SetupDialogModule(ctx);
        Item[] items = [new("1"), new("2"), new("3")];
        var received = new List<IReadOnlyList<Item>>();
        var cut = RenderWithCallback(ctx, items, selfIndex: 1, received);

        var open = cut.Find("button[aria-label='Переместить в любую позицию']").ClickAsync(new MouseEventArgs());
        cut.WaitForElement("dialog");
        await cut.Find(".join-typed-selector__list input[value='3']").ChangeAsync(new ChangeEventArgs { Value = "on" });
        await cut.FindAll("dialog button").Single(b => b.TextContent.Contains("Переместить")).ClickAsync(new MouseEventArgs());
        await cut.Find("dialog").TriggerEventAsync("onclose", EventArgs.Empty);
        await open;

        client.MoveAfterId.ShouldBe("3");
        Ids(received.ShouldHaveSingleItem()).ShouldBe(["1", "3", "2"]);
        Ids(items).ShouldBe(["1", "2", "3"]);
    }

    [Fact]
    public async Task UnexpectedFailure_ShowsGenericText()
    {
        using var ctx = CreateContext(new FailingMoveClient(new HttpRequestException("Response status code does not indicate success: 502 (Bad Gateway).")));

        var cut = await ClickUp(ctx);

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Не удалось переместить"));
        cut.Markup.ShouldNotContain("Bad Gateway");
    }

    /// <summary>
    /// Контрол стоит в каждой строке сетки ролей, а в диалоге «Переместить» — список всех соседей строки.
    /// Пока кнопку не нажали, диалога на странице нет, иначе разметка сетки растёт квадратично.
    /// </summary>
    [Fact]
    public void SortDialog_RenderedOnlyAfterButtonClick()
    {
        using var ctx = CreateContext();
        var dialogModule = ctx.JSInterop.SetupModule("./_content/JoinRpg.Common.WebComponents/component-interop.js");
        dialogModule.SetupVoid("showModal", _ => true).SetVoidResult();
        var cut = ctx.Render<JoinMoveControl<Item>>(p => p
            .Add(x => x.Items, Items)
            .Add(x => x.Self, Items[1]));

        cut.FindAll("dialog").ShouldBeEmpty();

        _ = cut.Find("button[aria-label='Переместить в любую позицию']").ClickAsync(new MouseEventArgs());

        // Диалог сначала появляется в разметке и только потом открывается: showModal нужен уже отрисованный <dialog>.
        cut.WaitForAssertion(() => dialogModule.VerifyInvoke("showModal"));
        cut.FindAll(".join-typed-selector__list input:not([value=''])").Select(i => i.GetAttribute("value")).ShouldBe(["1", "3"]);
    }

    /// <summary>
    /// При пререндере (до загрузки WebAssembly) нажатие ничего бы не сделало — кнопки неактивны.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Buttons_DisabledUntilInteractive(bool interactive)
    {
        using var ctx = CreateContext();
        ctx.SetRendererInfo(new RendererInfo(interactive ? "WebAssembly" : "Static", isInteractive: interactive));

        var cut = ctx.Render<JoinMoveControl<Item>>(p => p
            .Add(x => x.Items, Items)
            .Add(x => x.Self, Items[1]));

        var buttons = cut.FindAll("button");
        buttons.Count.ShouldBe(3);
        buttons.ShouldAllBe(b => b.HasAttribute("disabled") == !interactive);
    }

    /// <summary>
    /// Подпись «Поместить после» называет поле выбора для экранного диктора — и при повторном открытии диалога,
    /// когда поле выбора уже другое.
    /// </summary>
    [Fact]
    public async Task SortDialogLabel_NamesTheSelector_AlsoOnReopen()
    {
        using var ctx = CreateContext();
        SetupDialogModule(ctx);
        var cut = ctx.Render<JoinMoveControl<Item>>(p => p
            .Add(x => x.Items, Items)
            .Add(x => x.Self, Items[1]));

        for (var attempt = 0; attempt < 2; attempt++)
        {
            var open = cut.Find("button[aria-label='Переместить в любую позицию']").ClickAsync(new MouseEventArgs());
            cut.WaitForElement("dialog");

            var labelledBy = cut.Find("dialog .join-typed-selector__toggle").GetAttribute("aria-labelledby");
            labelledBy.ShouldNotBeNull();
            cut.Find($"[id='{labelledBy.Split(' ')[0]}']").TextContent.ShouldBe("Поместить после");

            await cut.FindAll("dialog button").Single(b => b.TextContent.Contains("Отменить")).ClickAsync(new MouseEventArgs());
            await cut.Find("dialog").TriggerEventAsync("onclose", EventArgs.Empty);
            await open;
            cut.FindAll("dialog").ShouldBeEmpty();
        }
    }

    [Fact]
    public void SkipGroup_WithoutOwnSize_TakesOuterGroupSize()
    {
        using var ctx = CreateContext();
        var buttons = MoveButtonClasses(RenderInGroup(ctx, skipGroup: true, size: null));

        buttons.Length.ShouldBe(3);
        buttons.ShouldAllBe(c => c.Contains("join-button--sm"));
    }

    [Fact]
    public void OwnSize_WinsOverGroup()
    {
        using var ctx = CreateContext();
        var buttons = MoveButtonClasses(RenderInGroup(ctx, skipGroup: true, size: SizeStyleEnum.ExtraSmall));

        buttons.Length.ShouldBe(3);
        buttons.ShouldAllBe(c => c.Contains("join-button--xs") && !c.Contains("join-button--sm"));
    }
}
