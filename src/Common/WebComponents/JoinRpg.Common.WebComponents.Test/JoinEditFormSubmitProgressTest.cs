using System.ComponentModel.DataAnnotations;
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
        [Parameter] public bool SecondButton { get; set; }

        public void HideButton()
        {
            ShowButton = false;
            StateHasChanged();
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            var submit = EventCallback.Factory.Create<EditContext>(this, ctx => OnValidSubmit(ctx));
            RenderFragment content = b =>
            {
                b.OpenComponent<DataAnnotationsValidator>(0);
                b.CloseComponent();
                if (ShowButton)
                {
                    RenderButton(b, 1, "first");
                }
                if (SecondButton)
                {
                    RenderButton(b, 2, "second");
                }
            };

            if (BareEditForm)
            {
                builder.OpenComponent<EditForm>(0);
                builder.AddComponentParameter(1, nameof(EditForm.Model), Model);
                builder.AddComponentParameter(2, nameof(EditForm.OnValidSubmit), submit);
                builder.AddComponentParameter(3, nameof(EditForm.ChildContent), (RenderFragment<EditContext>)(_ => content));
                builder.CloseComponent();
            }
            else
            {
                builder.OpenComponent<JoinEditForm>(10);
                builder.AddComponentParameter(11, nameof(JoinEditForm.FormName), "Test");
                builder.AddComponentParameter(12, nameof(JoinEditForm.Model), Model);
                builder.AddComponentParameter(13, nameof(JoinEditForm.OnValidSubmit), submit);
                builder.AddComponentParameter(14, nameof(JoinEditForm.ChildContent), content);
                builder.CloseComponent();
            }
        }

        private static void RenderButton(RenderTreeBuilder b, int sequence, string id)
        {
            b.OpenComponent<JoinButton>(sequence);
            b.SetKey(id);
            b.AddComponentParameter(sequence + 100, nameof(JoinButton.Label), Label);
            b.AddComponentParameter(sequence + 200, nameof(JoinButton.ProgressLabel), ProgressLabel);
            b.AddComponentParameter(sequence + 300, nameof(JoinButton.Submit), true);
            b.AddComponentParameter(sequence + 400, "id", id);
            b.CloseComponent();
        }
    }

    private static IRenderedComponent<FormHost> Render(BunitContext ctx, Func<EditContext, Task> onValidSubmit, FormModel? model = null, bool bare = false, bool secondButton = false)
        => ctx.Render<FormHost>(p => p
            .Add(x => x.Model, model ?? new FormModel())
            .Add(x => x.OnValidSubmit, onValidSubmit)
            .Add(x => x.BareEditForm, bare)
            .Add(x => x.SecondButton, secondButton));

    /// <summary>
    /// Нажатие на кнопку отправки. Как и браузер, bUnit после нажатия на <c>type="submit"</c> отправляет форму;
    /// задача завершается вместе с обработчиком отправки.
    /// </summary>
    private static Task ClickAndSubmit(IRenderedComponent<FormHost> cut, string buttonId = "first")
        => cut.Find($"#{buttonId}").ClickAsync(new MouseEventArgs());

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
    public async Task KeepSubmitProgress_AppliesOnlyToCurrentSubmit()
    {
        using var ctx = CreateContext();
        var keep = false;
        var cut = Render(ctx, editContext =>
        {
            if (keep)
            {
                editContext.KeepSubmitProgress();
            }
            return Task.CompletedTask;
        });

        keep = false;
        await ClickAndSubmit(cut);
        ButtonText(cut).ShouldNotContain(ProgressLabel);

        keep = true;
        await ClickAndSubmit(cut);
        ButtonText(cut).ShouldContain(ProgressLabel);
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
