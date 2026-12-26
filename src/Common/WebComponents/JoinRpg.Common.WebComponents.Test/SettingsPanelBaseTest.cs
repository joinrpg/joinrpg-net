using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;

namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// Контракт базы панелей настроек (#6583): сохранение загруженной модели, серверная ошибка в сводке
/// и её сброс правкой поля, исключение проверки после правки — в ErrorBoundary, а не в рендерер.
/// </summary>
public class SettingsPanelBaseTest : BunitContext
{
    public SettingsPanelBaseTest() => SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));

    public sealed class TestModel
    {
        [Required(ErrorMessage = "Введите название")]
        public string? Name { get; set; }
    }

    /// <summary>Наследник для теста: поле названия, сводка ошибок модели и кнопка сохранения.</summary>
    private sealed class TestPanel : SettingsPanelBase<TestModel>
    {
        [Parameter] public TestModel Loaded { get; set; } = null!;
        [Parameter] public Func<TestModel, Task> Save { get; set; } = _ => Task.CompletedTask;

        protected override Task<TestModel> LoadModel() => Task.FromResult(Loaded);

        protected override Task SaveModel(TestModel model) => Save(model);

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            if (editContext is null)
            {
                return;
            }
            builder.OpenComponent<EditForm>(0);
            builder.AddComponentParameter(1, nameof(EditForm.EditContext), editContext);
            builder.AddComponentParameter(2, nameof(EditForm.OnSubmit), EventCallback.Factory.Create<EditContext>(this, HandleSubmit));
            builder.AddComponentParameter(3, nameof(EditForm.ChildContent), (RenderFragment<EditContext>)(_ => b =>
            {
                b.OpenComponent<DataAnnotationsValidator>(0);
                b.CloseComponent();
                b.OpenComponent<JoinValidationSummary>(1);
                b.AddComponentParameter(2, nameof(JoinValidationSummary.Model), Model);
                b.CloseComponent();
                b.OpenComponent<InputText>(3);
                b.AddComponentParameter(4, nameof(InputText.Value), Model.Name);
                b.AddComponentParameter(5, nameof(InputText.ValueChanged), EventCallback.Factory.Create<string?>(this, v => Model.Name = v));
                b.AddComponentParameter(6, nameof(InputText.ValueExpression), (System.Linq.Expressions.Expression<Func<string?>>)(() => Model.Name));
                b.CloseComponent();
                b.OpenElement(7, "button");
                b.AddAttribute(8, "type", "submit");
                b.AddAttribute(9, "disabled", formInvalid);
                b.AddContent(10, "Сохранить");
                b.CloseElement();
            }));
            builder.CloseComponent();
            if (success)
            {
                builder.AddMarkupContent(11, "<p class=\"saved\">Сохранено</p>");
            }
        }
    }

    private IRenderedComponent<TestPanel> RenderPanel(TestModel loaded, Func<TestModel, Task>? save = null)
        => Render<TestPanel>(p =>
        {
            p.Add(x => x.Loaded, loaded);
            if (save is not null)
            {
                p.Add(x => x.Save, save);
            }
        });

    [Fact]
    public void SavesLoadedModel()
    {
        var loaded = new TestModel { Name = "Старое" };
        TestModel? saved = null;
        var cut = RenderPanel(loaded, m => { saved = m; return Task.CompletedTask; });

        cut.Find("input").Change("Новое");
        cut.Find("form").Submit();

        saved.ShouldBeSameAs(loaded);
        loaded.Name.ShouldBe("Новое");
        cut.FindAll(".saved").ShouldHaveSingleItem();
    }

    [Fact]
    public void FieldEditRevalidatesForm()
    {
        var cut = RenderPanel(new TestModel { Name = "Игра" });

        cut.Find("input").Change("");
        cut.WaitForAssertion(() => cut.Find("button").HasAttribute("disabled").ShouldBeTrue());

        cut.Find("input").Change("Игра 2");
        cut.WaitForAssertion(() => cut.Find("button").HasAttribute("disabled").ShouldBeFalse());
    }

    [Fact]
    public void ServerErrorIsShownInSummaryAndClearedByFieldEdit()
    {
        var cut = RenderPanel(new TestModel { Name = "Игра" }, _ => throw new ServerProblemException("Проект в архиве"));

        cut.Find("form").Submit();

        cut.Find(".join-validation-summary").TextContent.ShouldContain("Проект в архиве");
        cut.FindAll(".saved").ShouldBeEmpty();

        cut.Find("input").Change("Игра 2");

        // Ошибка прошлой попытки сохранения сбрасывается, форма снова проходит проверку
        cut.WaitForAssertion(() =>
        {
            cut.FindAll(".join-validation-summary li").ShouldBeEmpty();
            cut.Find("button").HasAttribute("disabled").ShouldBeFalse();
        });
    }

    [Fact]
    public void UnknownServerErrorIsShownWithGenericText()
    {
        var cut = RenderPanel(new TestModel { Name = "Игра" }, _ => throw new InvalidOperationException("подробности"));

        cut.Find("form").Submit();

        var summary = cut.Find(".join-validation-summary").TextContent;
        summary.ShouldContain("Неизвестная серверная ошибка при сохранении");
        summary.ShouldNotContain("подробности");
    }

    /// <summary>Проверка, бросающая исключение при асинхронной валидации поля.</summary>
    private sealed class ThrowingValidator : ComponentBase, IDisposable
    {
        [CascadingParameter] public EditContext EditContext { get; set; } = null!;
        [Parameter] public Func<bool> ShouldThrow { get; set; } = () => false;

        protected override void OnInitialized() => EditContext.OnValidationRequested += Validate;

        private void Validate(object? sender, ValidationRequestedEventArgs e)
        {
            if (ShouldThrow())
            {
                throw new InvalidOperationException("Сбой проверки");
            }
        }

        public void Dispose() => EditContext.OnValidationRequested -= Validate;
    }

    /// <summary>Панель с бросающей проверкой внутри ErrorBoundary.</summary>
    private sealed class ThrowingHost : ComponentBase
    {
        public bool Throw { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<ErrorBoundary>(0);
            builder.AddComponentParameter(1, nameof(ErrorBoundary.ChildContent), (RenderFragment)(b =>
            {
                b.OpenComponent<ThrowingPanel>(0);
                b.AddComponentParameter(1, nameof(ThrowingPanel.ShouldThrow), (Func<bool>)(() => Throw));
                b.CloseComponent();
            }));
            builder.AddComponentParameter(2, nameof(ErrorBoundary.ErrorContent), (RenderFragment<Exception>)(_ => b =>
                b.AddMarkupContent(0, "<p class=\"boundary\">Ошибка панели</p>")));
            builder.CloseComponent();
        }
    }

    private sealed class ThrowingPanel : SettingsPanelBase<TestModel>
    {
        [Parameter] public Func<bool> ShouldThrow { get; set; } = () => false;

        protected override Task<TestModel> LoadModel() => Task.FromResult(new TestModel { Name = "Игра" });

        protected override Task SaveModel(TestModel model) => Task.CompletedTask;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            if (editContext is null)
            {
                return;
            }
            builder.OpenComponent<CascadingValue<EditContext>>(0);
            builder.AddComponentParameter(1, nameof(CascadingValue<EditContext>.Value), editContext);
            builder.AddComponentParameter(2, nameof(CascadingValue<EditContext>.ChildContent), (RenderFragment)(b =>
            {
                b.OpenComponent<ThrowingValidator>(0);
                b.AddComponentParameter(1, nameof(ThrowingValidator.ShouldThrow), ShouldThrow);
                b.CloseComponent();
                b.OpenComponent<InputText>(2);
                b.AddComponentParameter(3, nameof(InputText.Value), Model.Name);
                b.AddComponentParameter(4, nameof(InputText.ValueChanged), EventCallback.Factory.Create<string?>(this, v => Model.Name = v));
                b.AddComponentParameter(5, nameof(InputText.ValueExpression), (System.Linq.Expressions.Expression<Func<string?>>)(() => Model.Name));
                b.CloseComponent();
            }));
            builder.CloseComponent();
        }
    }

    [Fact]
    public void ValidationFailureAfterFieldEditGoesToErrorBoundary()
    {
        var cut = Render<ThrowingHost>();

        cut.Instance.Throw = true;
        cut.Find("input").Change("Игра 2");

        cut.WaitForAssertion(() => cut.FindAll(".boundary").ShouldHaveSingleItem());
    }
}
