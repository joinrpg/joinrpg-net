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
/// Кнопка внутри формы подписывается на <see cref="EditContext.OnValidationStateChanged"/> (#6536):
/// подписка одна на кнопку и снимается вместе с ней, а выход из прогресса по валидации — только у кнопки,
/// которая отправила форму. Здесь форма — голый <c>EditForm</c> (только каскадный <see cref="EditContext"/>);
/// в <see cref="JoinEditForm"/> прогресс кнопки снимает сама форма — <see cref="JoinEditFormSubmitProgressTest"/>.
/// </summary>
public class JoinButtonEditContextTest
{
    private static BunitContext CreateContext()
    {
        var ctx = new BunitContext();
        ctx.Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        return ctx;
    }

    private static int SubscriberCount(EditContext editContext)
    {
        var field = typeof(EditContext).GetField(nameof(EditContext.OnValidationStateChanged), BindingFlags.Instance | BindingFlags.NonPublic)!;
        return (field.GetValue(editContext) as Delegate)?.GetInvocationList().Length ?? 0;
    }

    /// <summary>Родитель кнопки: форма с каскадным <see cref="EditContext"/> и кнопкой, которую можно убрать.</summary>
    private sealed class FormHost : ComponentBase
    {
        [Parameter] public EditContext EditContext { get; set; } = null!;
        [Parameter] public bool Show { get; set; } = true;
        [Parameter] public Action<RenderTreeBuilder> ButtonParameters { get; set; } = null!;

        public void Rerender() => StateHasChanged();

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<CascadingValue<EditContext>>(0);
            builder.AddComponentParameter(1, nameof(CascadingValue<EditContext>.Value), EditContext);
            builder.AddComponentParameter(2, nameof(CascadingValue<EditContext>.ChildContent), (RenderFragment)(b =>
            {
                if (Show)
                {
                    b.OpenComponent<JoinButton>(0);
                    ButtonParameters(b);
                    b.CloseComponent();
                }
            }));
            builder.CloseComponent();
        }
    }

    private static IRenderedComponent<FormHost> RenderInForm(BunitContext ctx, EditContext editContext, Action<RenderTreeBuilder> buttonParameters)
        => ctx.Render<FormHost>(p => p
            .Add(x => x.EditContext, editContext)
            .Add(x => x.ButtonParameters, buttonParameters));

    private static Task RerenderParent(IRenderedComponent<FormHost> cut) => cut.InvokeAsync(cut.Instance.Rerender);

    [Fact]
    public async Task ParentRerenders_DoNotAddSubscriptions()
    {
        using var ctx = CreateContext();
        var editContext = new EditContext(new object());
        var cut = RenderInForm(ctx, editContext, b => b.AddComponentParameter(1, nameof(JoinButton.Label), "Проверить"));

        await RerenderParent(cut);
        await RerenderParent(cut);
        await RerenderParent(cut);

        SubscriberCount(editContext).ShouldBe(1);
    }

    [Fact]
    public void RemovedButton_Unsubscribes()
    {
        using var ctx = CreateContext();
        var editContext = new EditContext(new object());
        var cut = RenderInForm(ctx, editContext, b => b.AddComponentParameter(1, nameof(JoinButton.Label), "Проверить"));

        cut.Render(p => p.Add(x => x.Show, false));

        SubscriberCount(editContext).ShouldBe(0);
    }

    [Fact]
    public void ChangedEditContext_MovesSubscription()
    {
        using var ctx = CreateContext();
        var first = new EditContext(new object());
        var second = new EditContext(new object());
        var cut = RenderInForm(ctx, first, b => b.AddComponentParameter(1, nameof(JoinButton.Label), "Проверить"));

        cut.Render(p => p.Add(x => x.EditContext, second));

        SubscriberCount(first).ShouldBe(0);
        SubscriberCount(second).ShouldBe(1);
    }

    [Fact]
    public async Task NotSubmitButton_StaysInProgress_WhenValidationStateChanges()
    {
        using var ctx = CreateContext();
        var editContext = new EditContext(new object());
        var check = new TaskCompletionSource();
        var cut = RenderInForm(ctx, editContext, b =>
        {
            b.AddComponentParameter(1, nameof(JoinButton.Label), "Проверить");
            b.AddComponentParameter(2, nameof(JoinButton.ProgressLabel), "Проверяем");
            b.AddComponentParameter(3, nameof(JoinButton.OnClick), EventCallback.Factory.Create<ButtonClickEventArgs>(this, async args =>
            {
                await check.Task;
                args.ExitProgressState = true;
            }));
        });

        var click = cut.Find("button").ClickAsync(new MouseEventArgs());
        cut.Find("button").TextContent.ShouldContain("Проверяем");

        await cut.InvokeAsync(editContext.NotifyValidationStateChanged);

        cut.Find("button").TextContent.ShouldContain("Проверяем");
        cut.Find("button").HasAttribute("disabled").ShouldBeFalse();

        check.SetResult();
        await click;
        cut.Find("button").TextContent.ShouldContain("Проверить");
    }

    [Fact]
    public async Task SubmitButton_ExitsProgress_WhenSubmitFailsValidation()
    {
        using var ctx = CreateContext();
        var model = new object();
        var editContext = new EditContext(model);
        var messages = new ValidationMessageStore(editContext);
        var cut = RenderInForm(ctx, editContext, b =>
        {
            b.AddComponentParameter(1, nameof(JoinButton.Label), "Сохранить");
            b.AddComponentParameter(2, nameof(JoinButton.ProgressLabel), "Сохраняем");
            b.AddComponentParameter(3, nameof(JoinButton.Submit), true);
        });

        await cut.Find("button").ClickAsync(new MouseEventArgs());
        cut.Find("button").TextContent.ShouldContain("Сохраняем");

        // Так EditForm сообщает о результате валидации при отправке.
        messages.Add(new FieldIdentifier(model, "Name"), "Обязательное поле");
        await cut.InvokeAsync(editContext.NotifyValidationStateChanged);

        cut.Find("button").TextContent.ShouldContain("Сохранить");
        cut.Find("button").TextContent.ShouldNotContain("Сохраняем");
    }

    /// <summary>
    /// В голом <c>EditForm</c> успешная валидация тоже снимает прогресс отправившей кнопки: когда закончится
    /// <c>OnValidSubmit</c>, кнопка не знает, а форма без перехода на другую страницу иначе оставила бы её
    /// в прогрессе навсегда. <see cref="JoinEditForm"/> держит прогресс до конца обработчика (#6696).
    /// </summary>
    [Fact]
    public async Task SubmitButton_ExitsProgress_WhenSubmitPassesValidation()
    {
        using var ctx = CreateContext();
        var editContext = new EditContext(new object());
        var cut = RenderInForm(ctx, editContext, b =>
        {
            b.AddComponentParameter(1, nameof(JoinButton.Label), "Сохранить");
            b.AddComponentParameter(2, nameof(JoinButton.ProgressLabel), "Сохраняем");
            b.AddComponentParameter(3, nameof(JoinButton.Submit), true);
        });

        await cut.Find("button").ClickAsync(new MouseEventArgs());
        cut.Find("button").TextContent.ShouldContain("Сохраняем");

        await cut.InvokeAsync(editContext.NotifyValidationStateChanged);

        cut.Find("button").TextContent.ShouldNotContain("Сохраняем");
    }
}
