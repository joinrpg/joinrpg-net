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

    private static readonly IList<Item> Items = [new("1"), new("2"), new("3")];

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
        => [.. cut.FindAll("[role=group] > button, [role=group] > .join-tooltip-container button")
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

    /// <summary>Отказ сервера (например, проект заблокирован) показывается, а порядок не меняется (#5735).</summary>
    [Fact]
    public async Task ServerRefusal_IsShown()
    {
        using var ctx = CreateContext(new FailingMoveClient(new ServerProblemException("Проект заблокирован на время восстановления данных")));

        var cut = await ClickUp(ctx);

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Проект заблокирован на время восстановления данных"));
        cut.Instance.Items.Select(i => i.Id).ShouldBe(["1", "2", "3"]);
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
        cut.FindAll(".join-select__list input:not([value=''])").Select(i => i.GetAttribute("value")).ShouldBe(["1", "3"]);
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
    /// Оформление подписи в диалоге сортировки — в scoped CSS компонента, опора на Bootstrap
    /// (class="control-label") запрещена: без Bootstrap CSS подпись должна выглядеть так же (#6146).
    /// </summary>
    [Fact]
    public void SortDialogLabel_DoesNotUseBootstrapControlLabelClass()
    {
        using var ctx = CreateContext();
        var dialogModule = ctx.JSInterop.SetupModule("./_content/JoinRpg.Common.WebComponents/component-interop.js");
        dialogModule.SetupVoid("showModal", _ => true).SetVoidResult();
        var cut = ctx.Render<JoinMoveControl<Item>>(p => p
            .Add(x => x.Items, Items)
            .Add(x => x.Self, Items[1]));

        _ = cut.Find("button[aria-label='Переместить в любую позицию']").ClickAsync(new MouseEventArgs());

        cut.WaitForAssertion(() =>
        {
            var label = cut.Find("dialog label");
            label.ClassList.ShouldNotContain("control-label");
            label.ClassList.ShouldContain("join-move__label");
        });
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
