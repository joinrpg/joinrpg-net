using JoinRpg.Common.WebComponents.Dialog;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// Размер группы доходит до кнопок через каскад, а не через правило Bootstrap 3
/// <c>.btn-group-sm &gt; .btn</c>, которое не видит кнопку в обёртке подсказки.
/// </summary>
public class JoinButtonGroupTest
{
    private static BunitContext CreateContext()
    {
        var ctx = new BunitContext();
        ctx.Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        return ctx;
    }

    private static string[] ButtonClasses(IRenderedComponent<JoinButtonGroup> cut, string selector)
        => [.. cut.FindAll(selector).Select(b => b.GetAttribute("class") ?? "")];

    [Fact]
    public void Group_DoesNotUseBootstrapButtonGroup()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinButtonGroup>(p => p
            .Add(x => x.Size, SizeStyleEnum.Small)
            .AddChildContent<JoinButton>(b => b.Add(x => x.Label, "Кнопка")));

        var group = cut.Find("[role=group]");
        group.ClassList.ShouldContain("join-button-group");
        group.ClassList.ShouldNotContain("btn-group");
        group.ClassList.ShouldNotContain("btn-group-sm");
    }

    /// <summary>Название группы для экранного диктора и класс раскладки задаются атрибутами.</summary>
    [Fact]
    public void AdditionalAttributes_GoToGroup_ClassIsAppended()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinButtonGroup>(p => p
            .Add(x => x.Vertical, true)
            .AddUnmatched("aria-label", "Действия")
            .AddUnmatched("class", "my-layout")
            .AddChildContent<JoinButton>(b => b.Add(x => x.Label, "Кнопка")));

        var group = cut.Find("[role=group]");
        group.GetAttribute("aria-label").ShouldBe("Действия");
        group.ClassList.ShouldBe(["join-button-group", "join-button-group--vertical", "my-layout"], ignoreOrder: true);
    }

    /// <summary>
    /// Группа без размера каскадирует <c>null</c>, а не <see cref="SizeStyleEnum.Medium"/>:
    /// у вложенных компонентов размер «не задан», а не «средний».
    /// </summary>
    [Fact]
    public void GroupWithoutSize_CascadesNull()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinButtonGroup>(p => p.AddChildContent<GroupSizeProbe>());

        cut.FindComponent<GroupSizeProbe>().Instance.ReceivedSize.ShouldBeNull();
        cut.FindComponent<GroupSizeProbe>().Instance.Rendered.ShouldBeTrue();
    }

    /// <summary>Приёмник каскадного размера группы — так его получают JoinButton и JoinDropdownButton.</summary>
    private class GroupSizeProbe : ComponentBase
    {
        // Совпадает с внутренней константой JoinButtonGroup.GroupSizeCascadeName
        [CascadingParameter(Name = "JoinButtonGroupSize")]
        public SizeStyleEnum? ReceivedSize { get; set; } = SizeStyleEnum.Large;

        public bool Rendered { get; private set; }

        protected override void OnParametersSet() => Rendered = true;
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Подсказка")]
    public void SmallGroup_MakesButtonSmall_WithOrWithoutTooltip(string? title)
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinButtonGroup>(p => p
            .Add(x => x.Size, SizeStyleEnum.Small)
            .AddChildContent<JoinButton>(b => b
                .Add(x => x.Label, "Кнопка")
                .Add(x => x.Title, title)));

        ButtonClasses(cut, "button").ShouldHaveSingleItem().Split(' ').ShouldContain("join-button--sm");
    }

    [Fact]
    public void ButtonOwnSize_WinsOverGroup()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinButtonGroup>(p => p
            .Add(x => x.Size, SizeStyleEnum.Small)
            .AddChildContent<JoinButton>(b => b
                .Add(x => x.Label, "Кнопка")
                .Add(x => x.Size, SizeStyleEnum.Large)));

        var classes = ButtonClasses(cut, "button").ShouldHaveSingleItem().Split(' ');
        classes.ShouldContain("join-button--lg");
        classes.ShouldNotContain("join-button--sm");
    }

    [Fact]
    public void ConfirmationDialogButtons_DoNotInheritGroupSize()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinButtonGroup>(p => p
            .Add(x => x.Size, SizeStyleEnum.Small)
            .AddChildContent<JoinButton>(b => b
                .Add(x => x.Label, "Удалить")
                .Add(x => x.AutoConfirm, true)
                .Add(x => x.AutoConfirmMessage, "Точно?")));

        var dialogButtons = ButtonClasses(cut, "dialog .join-dialog-footer button");
        dialogButtons.ShouldNotBeEmpty();
        dialogButtons.ShouldAllBe(c => !c.Split(' ', StringSplitOptions.None).Contains("join-button--sm"));
    }

    /// <summary>
    /// Диалог в группе бывает и не от AutoConfirm: например, сортировка у JoinMoveControl SkipGroup="true"
    /// в таблице значений поля (FieldValuesListControl) лежит прямо в группе Size=Small.
    /// </summary>
    [Fact]
    public void AnyDialogButtons_DoNotInheritGroupSize()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinButtonGroup>(p => p
            .Add(x => x.Size, SizeStyleEnum.Small)
            .AddChildContent<JoinDialog>(d => d
                .Add(x => x.ChildContent, "Содержимое")
                .Add(x => x.Buttons, [new DialogButton(ButtonPreset.Ok), new DialogButton(ButtonPreset.Cancel)])));

        var dialogButtons = ButtonClasses(cut, "dialog .join-dialog-footer button");
        dialogButtons.Length.ShouldBe(2);
        dialogButtons.ShouldAllBe(c => !c.Split(' ', StringSplitOptions.None).Contains("join-button--sm"));
    }

    [Fact]
    public void SkipGroup_RendersNoWrapper_AndPassesOuterSizeThrough()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinButtonGroup>(p => p
            .Add(x => x.Size, SizeStyleEnum.Small)
            .AddChildContent<JoinButtonGroup>(inner => inner
                .Add(x => x.SkipGroup, true)
                .Add(x => x.Size, SizeStyleEnum.Large)
                .AddChildContent<JoinButton>(b => b.Add(x => x.Label, "Кнопка"))));

        cut.FindAll("[role=group]").Count.ShouldBe(1);
        ButtonClasses(cut, "button").ShouldHaveSingleItem().Split(' ').ShouldContain("join-button--sm");
    }

    [Fact]
    public void ButtonOutsideGroup_HasNoSizeClass()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinButton>(b => b.Add(x => x.Label, "Кнопка"));

        cut.Find("button").ClassList.ShouldAllBe(c => c != "join-button--sm" && c != "join-button--lg" && c != "join-button--xs");
    }
}
