using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;

namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// Контракт <see cref="JoinValidationSummary"/>: семантика штатного <see cref="ValidationSummary"/> (без <c>Model</c> —
/// все сообщения формы, с <c>Model</c> — только ошибки модели целиком, без ошибок — ничего), обновление при изменении
/// валидации формы и доступность — <c>role="alert"</c> на обёртке, а не на списке.
/// </summary>
public class JoinValidationSummaryTest : BunitContext
{
    private sealed class Model
    {
        [Required(ErrorMessage = FieldError)]
        public string Name { get; set; } = "";
    }

    private const string FieldError = "Укажите имя";
    private const string ModelError = "Проект в архиве";

    private readonly Model model = new();
    private readonly EditContext editContext;
    private readonly ValidationMessageStore messages;

    public JoinValidationSummaryTest()
    {
        editContext = new EditContext(model);
        messages = new ValidationMessageStore(editContext);
    }

    private IRenderedComponent<CascadingValue<EditContext>> RenderSummary(object? summaryModel = null)
        => Render<CascadingValue<EditContext>>(p => p
            .Add(x => x.Value, editContext)
            .AddChildContent<JoinValidationSummary>(s => s.Add(x => x.Model, summaryModel)));

    private void AddModelError() => messages.Add(new FieldIdentifier(model, string.Empty), ModelError);

    private static string[] Items(IRenderedComponent<CascadingValue<EditContext>> cut)
        => [.. cut.FindAll(".join-validation-summary li").Select(item => item.TextContent)];

    [Fact]
    public void WithoutErrors_RendersNothing()
    {
        var cut = RenderSummary();

        cut.Markup.Trim().ShouldBeEmpty();
    }

    [Fact]
    public async Task ValidationFailure_ShowsErrorsAsListInsideAlert()
    {
        _ = editContext.EnableDataAnnotationsValidation(Services);
        var cut = RenderSummary();

        _ = await cut.InvokeAsync(() => editContext.ValidateAsync());

        var alert = cut.Find("[role=alert]");
        alert.ClassList.ShouldContain("join-validation-summary");
        // Роль — на обёртке: на ul она отняла бы у пунктов список.
        alert.QuerySelector("ul")!.HasAttribute("role").ShouldBeFalse();
        alert.QuerySelectorAll("ul > li.join-validation-summary__message").Select(li => li.TextContent).ShouldBe([FieldError]);
    }

    [Fact]
    public void WithoutModel_ShowsFieldAndModelErrors()
    {
        messages.Add(() => model.Name, FieldError);
        AddModelError();

        var cut = RenderSummary();

        Items(cut).ShouldBe([FieldError, ModelError], ignoreOrder: true);
    }

    [Fact]
    public void WithModel_ShowsOnlyModelErrors()
    {
        messages.Add(() => model.Name, FieldError);
        AddModelError();

        var cut = RenderSummary(model);

        Items(cut).ShouldBe([ModelError]);
    }

    [Fact]
    public void WithModel_FieldErrorsOnly_RendersNothing()
    {
        messages.Add(() => model.Name, FieldError);

        var cut = RenderSummary(model);

        cut.Markup.Trim().ShouldBeEmpty();
    }

    [Fact]
    public void ErrorFixed_SummaryDisappears()
    {
        AddModelError();
        var cut = RenderSummary(model);
        Items(cut).ShouldBe([ModelError]);

        messages.Clear();
        cut.InvokeAsync(editContext.NotifyValidationStateChanged);

        cut.Markup.Trim().ShouldBeEmpty();
    }

    [Fact]
    public void NewEditContext_FollowsIt()
    {
        var cut = RenderSummary();
        var otherModel = new Model();
        var otherContext = new EditContext(otherModel);
        cut.Render(p => p
            .Add(x => x.Value, otherContext)
            .AddChildContent<JoinValidationSummary>());

        new ValidationMessageStore(otherContext).Add(() => otherModel.Name, FieldError);
        cut.InvokeAsync(otherContext.NotifyValidationStateChanged);

        Items(cut).ShouldBe([FieldError]);
    }

    [Fact]
    public void AdditionalAttributes_ClassIsAppendedAndRoleCanBeReplaced()
    {
        AddModelError();

        var cut = Render<CascadingValue<EditContext>>(p => p
            .Add(x => x.Value, editContext)
            .AddChildContent<JoinValidationSummary>(s => s
                .AddUnmatched("class", "extra")
                .AddUnmatched("role", "none")));

        var root = cut.Find(".join-validation-summary");
        root.GetAttribute("class").ShouldBe("join-validation-summary extra");
        root.GetAttribute("role").ShouldBe("none");
    }

    [Fact]
    public void WithoutEditContext_Throws()
        => Should.Throw<InvalidOperationException>(() => Render<JoinValidationSummary>());

    /// <summary>
    /// <see cref="JoinValidationSummary"/> с ошибкой модели в каскадном <see cref="EditContext"/> — для общих тестов
    /// стандартов (<see cref="ComponentAdditionalAttributesClassTest"/>), которые рендерят компонент с минимальными
    /// параметрами: без ошибки он ничего не выводит, а без формы падает, как штатный.
    /// </summary>
    internal sealed class WithError : ComponentBase
    {
        private readonly Model errorModel = new();
        private EditContext? context;

        [Parameter(CaptureUnmatchedValues = true)]
        public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

        protected override void OnInitialized()
        {
            context = new EditContext(errorModel);
            new ValidationMessageStore(context).Add(new FieldIdentifier(errorModel, string.Empty), ModelError);
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<CascadingValue<EditContext>>(0);
            builder.AddComponentParameter(1, nameof(CascadingValue<EditContext>.Value), context);
            builder.AddComponentParameter(2, nameof(CascadingValue<EditContext>.ChildContent), (RenderFragment)(b =>
            {
                b.OpenComponent<JoinValidationSummary>(0);
                b.AddMultipleAttributes(1, AdditionalAttributes);
                b.CloseComponent();
            }));
            builder.CloseComponent();
        }
    }
}
