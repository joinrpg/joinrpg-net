using System.ComponentModel.DataAnnotations;
using System.Reflection;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// Кнопка <see cref="JoinButton.Submit"/> в интерактивной <see cref="JoinEditForm"/> держит прогресс до конца
/// обработчика отправки (#6696): неуспешная валидация снимает его сразу, исключение и обычное завершение — после
/// обработчика, а <see cref="EditContextSubmitProgressExtensions.KeepSubmitProgress"/> оставляет. Голый
/// <c>EditForm</c> ведёт себя по-старому — снимает прогресс на валидации.
/// </summary>
public class JoinEditFormSubmitProgressTest
{
    private const string Label = "Сохранить";
    private const string ProgressLabel = "Сохраняем";

    private sealed class FormModel
    {
        [Required]
        public string Name { get; set; } = "заполнено";
    }

    private static BunitContext CreateContext()
    {
        var ctx = new BunitContext();
        ctx.Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        return ctx;
    }

    /// <summary>Форма с валидатором и кнопками отправки; обработчик отправки задаёт тест.</summary>
    private sealed class FormHost : ComponentBase
    {
        [Parameter] public FormModel Model { get; set; } = new();
        [Parameter] public Func<EditContext, Task> OnValidSubmit { get; set; } = _ => Task.CompletedTask;
        [Parameter] public bool ShowButton { get; set; } = true;
        [Parameter] public bool BareEditForm { get; set; }
        [Parameter] public bool Static { get; set; }

        /// <summary>Обработчик задан через <see cref="JoinEditForm.OnSubmit"/>, а не <see cref="JoinEditForm.OnValidSubmit"/>.</summary>
        [Parameter] public bool UseOnSubmit { get; set; }

        [Parameter] public bool SecondButton { get; set; }
        [Parameter] public bool FirstAutoProgress { get; set; } = true;
        [Parameter] public bool FirstInProgress { get; set; }

        public EditContext EditContext { get; private set; } = null!;

        public void HideButton()
        {
            ShowButton = false;
            StateHasChanged();
        }

        protected override void OnInitialized() => EditContext = new EditContext(Model);

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            var submit = EventCallback.Factory.Create<EditContext>(this, ctx => OnValidSubmit(ctx));
            RenderFragment content = b =>
            {
                b.OpenComponent<DataAnnotationsValidator>(0);
                b.CloseComponent();
                if (ShowButton)
                {
                    b.OpenComponent<JoinButton>(1);
                    b.SetKey("first");
                    AddButtonParameters(b, "first");
                    b.AddComponentParameter(6, nameof(JoinButton.AutoProgress), FirstAutoProgress);
                    b.AddComponentParameter(7, nameof(JoinButton.InProgress), FirstInProgress);
                    b.CloseComponent();
                }
                if (SecondButton)
                {
                    b.OpenComponent<JoinButton>(10);
                    b.SetKey("second");
                    AddButtonParameters(b, "second");
                    b.CloseComponent();
                }
            };

            if (BareEditForm)
            {
                builder.OpenComponent<EditForm>(0);
                builder.AddComponentParameter(1, nameof(EditForm.EditContext), EditContext);
                builder.AddComponentParameter(2, nameof(EditForm.OnValidSubmit), submit);
                builder.AddComponentParameter(3, nameof(EditForm.ChildContent), (RenderFragment<EditContext>)(_ => content));
                builder.CloseComponent();
            }
            else
            {
                builder.OpenComponent<JoinEditForm>(10);
                builder.AddComponentParameter(11, nameof(JoinEditForm.FormName), "Test");
                builder.AddComponentParameter(12, nameof(JoinEditForm.EditContext), EditContext);
                builder.AddComponentParameter(13, nameof(JoinEditForm.Static), Static);
                if (UseOnSubmit)
                {
                    builder.AddComponentParameter(14, nameof(JoinEditForm.OnSubmit), EventCallback.Factory.Create(this, () => OnValidSubmit(EditContext)));
                }
                else
                {
                    builder.AddComponentParameter(15, nameof(JoinEditForm.OnValidSubmit), submit);
                }
                builder.AddComponentParameter(16, nameof(JoinEditForm.ChildContent), content);
                builder.CloseComponent();
            }
        }

        private static void AddButtonParameters(RenderTreeBuilder b, string id)
        {
            b.AddComponentParameter(2, nameof(JoinButton.Label), Label);
            b.AddComponentParameter(3, nameof(JoinButton.ProgressLabel), ProgressLabel);
            b.AddComponentParameter(4, nameof(JoinButton.Submit), true);
            b.AddComponentParameter(5, "id", id);
        }
    }

    private static IRenderedComponent<FormHost> Render(
        BunitContext ctx,
        Func<EditContext, Task> onValidSubmit,
        FormModel? model = null,
        bool bare = false,
        bool secondButton = false,
        Action<ComponentParameterCollectionBuilder<FormHost>>? parameters = null)
        => ctx.Render<FormHost>(p =>
        {
            p.Add(x => x.Model, model ?? new FormModel())
                .Add(x => x.OnValidSubmit, onValidSubmit)
                .Add(x => x.BareEditForm, bare)
                .Add(x => x.SecondButton, secondButton);
            parameters?.Invoke(p);
        });

    /// <summary>
    /// Нажатие на кнопку отправки. Как и браузер, bUnit после нажатия на <c>type="submit"</c> отправляет форму;
    /// задача завершается вместе с обработчиком отправки.
    /// </summary>
    private static Task ClickAndSubmit(IRenderedComponent<FormHost> cut, string buttonId = "first")
        => cut.Find($"#{buttonId}").ClickAsync(new MouseEventArgs());

    /// <summary>
    /// Нажатие, после которого форма не отправилась (в браузере — не пустила нативная проверка). bUnit после любого
    /// <c>onclick</c> по кнопке <c>type="submit"</c> отправляет форму, поэтому обработчик нажатия вызывается напрямую.
    /// </summary>
    private static async Task ClickWithoutSubmit(IRenderedComponent<FormHost> cut, string buttonId = "first")
    {
        var button = cut.FindComponents<JoinButton>().Single(b => b.Find("button").Id == buttonId);
        var onClick = typeof(JoinButton).GetMethod("OnClickHappened", BindingFlags.Instance | BindingFlags.NonPublic)!;
        await button.InvokeAsync(() => (Task)onClick.Invoke(button.Instance, [new MouseEventArgs()])!);
        // После настоящего события Blazor перерисовал бы кнопку сам.
        button.Render();
    }

    private static string ButtonText(IRenderedComponent<FormHost> cut, string buttonId = "first") => cut.Find($"#{buttonId}").TextContent;

    [Fact]
    public async Task ValidSubmit_KeepsProgress_UntilHandlerCompletes()
    {
        using var ctx = CreateContext();
        var handler = new TaskCompletionSource();
        var cut = Render(ctx, _ => handler.Task);

        var submit = ClickAndSubmit(cut);

        ButtonText(cut).ShouldContain(ProgressLabel);

        handler.SetResult();
        await submit;

        ButtonText(cut).ShouldContain(Label);
        ButtonText(cut).ShouldNotContain(ProgressLabel);
    }

    [Fact]
    public async Task ValidSubmit_ExitsProgress_WhenHandlerThrows()
    {
        using var ctx = CreateContext();
        var handler = new TaskCompletionSource();
        var cut = Render(ctx, _ => handler.Task);

        var submit = ClickAndSubmit(cut);
        ButtonText(cut).ShouldContain(ProgressLabel);

        handler.SetException(new InvalidOperationException("сбой"));
        // Отправку после нажатия bUnit запускает сам и исключение её обработчика нажатию не пробрасывает.
        await submit;

        ButtonText(cut).ShouldNotContain(ProgressLabel);
    }

    [Fact]
    public async Task ValidSubmit_KeepsProgress_WhenHandlerAsksToKeep()
    {
        using var ctx = CreateContext();
        var cut = Render(ctx, async editContext =>
        {
            await Task.Yield();
            editContext.KeepSubmitProgress();
        });

        await ClickAndSubmit(cut);

        ButtonText(cut).ShouldContain(ProgressLabel);
    }

    [Fact]
    public async Task KeepSubmitProgress_OutsideSubmitHandler_DoesNothing()
    {
        using var ctx = CreateContext();
        var handler = new TaskCompletionSource();
        var cut = Render(ctx, _ => handler.Task);

        // Пометка до отправки на неё не переносится.
        cut.Instance.EditContext.KeepSubmitProgress();
        var submit = ClickAndSubmit(cut);
        handler.SetResult();
        await submit;

        ButtonText(cut).ShouldNotContain(ProgressLabel);
    }

    [Fact]
    public async Task OnSubmit_KeepsProgress_UntilHandlerCompletes()
    {
        using var ctx = CreateContext();
        var handler = new TaskCompletionSource();
        var cut = Render(ctx, _ => handler.Task, parameters: p => p.Add(x => x.UseOnSubmit, true));

        var submit = ClickAndSubmit(cut);
        ButtonText(cut).ShouldContain(ProgressLabel);

        handler.SetResult();
        await submit;
        ButtonText(cut).ShouldNotContain(ProgressLabel);
    }

    [Fact]
    public async Task OnSubmit_KeepSubmitProgress_KeepsProgress()
    {
        using var ctx = CreateContext();
        var cut = Render(ctx, editContext =>
        {
            editContext.KeepSubmitProgress();
            return Task.CompletedTask;
        }, parameters: p => p.Add(x => x.UseOnSubmit, true));

        await ClickAndSubmit(cut);

        ButtonText(cut).ShouldContain(ProgressLabel);
    }

    /// <summary>При <see cref="JoinButton.AutoProgress"/> = <c>false</c> прогрессом управляет родитель: нажатие его не включает.</summary>
    [Fact]
    public async Task AutoProgressFalse_ButtonDoesNotEnterProgress()
    {
        using var ctx = CreateContext();
        var handler = new TaskCompletionSource();
        var cut = Render(ctx, _ => handler.Task, parameters: p => p.Add(x => x.FirstAutoProgress, false));

        var submit = ClickAndSubmit(cut);
        ButtonText(cut).ShouldNotContain(ProgressLabel);

        handler.SetResult();
        await submit;
    }

    /// <summary>Прогресс, который родитель держит через <see cref="JoinButton.InProgress"/>, форма не снимает.</summary>
    [Fact]
    public async Task ParentInProgress_NotRemovedByForm()
    {
        using var ctx = CreateContext();
        var cut = Render(ctx, _ => Task.CompletedTask, parameters: p => p.Add(x => x.FirstInProgress, true));

        await cut.Find("form").SubmitAsync();

        ButtonText(cut).ShouldContain(ProgressLabel);
    }

    /// <summary>Статическая форма обработчики не оборачивает: кнопка ведёт себя, как в голом <c>EditForm</c>.</summary>
    [Fact]
    public async Task StaticForm_ExitsProgress_OnValidation()
    {
        using var ctx = CreateContext();
        var handler = new TaskCompletionSource();
        var cut = Render(ctx, _ => handler.Task, parameters: p => p.Add(x => x.Static, true));

        var submit = ClickAndSubmit(cut);
        ButtonText(cut).ShouldNotContain(ProgressLabel);

        handler.SetResult();
        await submit;
    }

    /// <summary>
    /// Нажатие без отправки (браузер не пустил её нативной проверкой): изменение поля снимает прогресс, как в голом
    /// <c>EditForm</c> его сняла бы валидация.
    /// </summary>
    [Fact]
    public async Task ClickWithoutSubmit_FieldChange_ExitsProgress()
    {
        using var ctx = CreateContext();
        var cut = Render(ctx, _ => Task.CompletedTask);

        await ClickWithoutSubmit(cut);
        ButtonText(cut).ShouldContain(ProgressLabel);

        await cut.InvokeAsync(() => cut.Instance.EditContext.NotifyFieldChanged(FieldIdentifier.Create(() => cut.Instance.Model.Name)));

        ButtonText(cut).ShouldNotContain(ProgressLabel);
    }

    /// <summary>Нажатие без отправки, потом отправка другой кнопкой: первая кнопка выходит из прогресса.</summary>
    [Fact]
    public async Task ClickWithoutSubmit_ThenOtherButtonSubmits_FirstExitsProgress()
    {
        using var ctx = CreateContext();
        var handler = new TaskCompletionSource();
        var cut = Render(ctx, _ => handler.Task, secondButton: true);

        await ClickWithoutSubmit(cut, "first");
        var submit = ClickAndSubmit(cut, "second");

        ButtonText(cut, "first").ShouldNotContain(ProgressLabel);
        ButtonText(cut, "second").ShouldContain(ProgressLabel);

        handler.SetResult();
        await submit;
        ButtonText(cut, "second").ShouldNotContain(ProgressLabel);
    }

    [Fact]
    public async Task InvalidSubmit_ExitsProgress_Immediately()
    {
        using var ctx = CreateContext();
        var called = false;
        var cut = Render(ctx, _ =>
        {
            called = true;
            return Task.CompletedTask;
        }, new FormModel { Name = "" });

        await ClickAndSubmit(cut);

        called.ShouldBeFalse();
        ButtonText(cut).ShouldNotContain(ProgressLabel);
    }

    [Fact]
    public async Task ButtonRemovedDuringHandler_DoesNotThrow()
    {
        using var ctx = CreateContext();
        var handler = new TaskCompletionSource();
        var cut = Render(ctx, _ => handler.Task);

        var submit = ClickAndSubmit(cut);
        await cut.InvokeAsync(cut.Instance.HideButton);
        cut.FindAll("button").ShouldBeEmpty();

        handler.SetResult();
        await submit;

        cut.FindAll("button").ShouldBeEmpty();
    }

    [Fact]
    public async Task RepeatedSubmit_DuringHandler_IsIgnored()
    {
        using var ctx = CreateContext();
        var handler = new TaskCompletionSource();
        var calls = 0;
        var cut = Render(ctx, _ =>
        {
            calls++;
            return handler.Task;
        }, secondButton: true);

        var submit = ClickAndSubmit(cut, "first");
        // Нажатие на вторую кнопку отправляет форму ещё раз — обработчик идёт, отправка игнорируется,
        // а вторая кнопка сразу выходит из прогресса.
        await ClickAndSubmit(cut, "second");

        calls.ShouldBe(1);
        ButtonText(cut, "first").ShouldContain(ProgressLabel);
        ButtonText(cut, "second").ShouldNotContain(ProgressLabel);

        handler.SetResult();
        await submit;
        ButtonText(cut, "first").ShouldNotContain(ProgressLabel);

        // Обработчик закончился — форму снова можно отправить.
        await ClickAndSubmit(cut, "second");
        calls.ShouldBe(2);
    }

    [Fact]
    public async Task RepeatedSubmit_AfterKeepSubmitProgress_IsIgnored()
    {
        using var ctx = CreateContext();
        var calls = 0;
        var cut = Render(ctx, editContext =>
        {
            calls++;
            editContext.KeepSubmitProgress();
            return Task.CompletedTask;
        });

        await ClickAndSubmit(cut);
        await cut.Find("form").SubmitAsync();

        calls.ShouldBe(1);
        ButtonText(cut).ShouldContain(ProgressLabel);
    }

    /// <summary>Голый <c>EditForm</c> о конце обработчика кнопке не сообщает — прогресс снимает валидация (#6536).</summary>
    [Fact]
    public async Task BareEditForm_ExitsProgress_OnValidation()
    {
        using var ctx = CreateContext();
        var handler = new TaskCompletionSource();
        var cut = Render(ctx, _ => handler.Task, bare: true);

        var submit = ClickAndSubmit(cut);

        ButtonText(cut).ShouldNotContain(ProgressLabel);

        handler.SetResult();
        await submit;
    }
}
