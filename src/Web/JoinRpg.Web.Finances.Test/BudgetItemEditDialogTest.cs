using Bunit;
using JoinRpg.Common.PrimitiveTypes.Users;
using JoinRpg.Common.WebComponents;
using JoinRpg.DomainTypes.Finances;
using JoinRpg.Web.Finances.BudgetItems;
using JoinRpg.Web.ProjectCommon;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Xunit;

namespace JoinRpg.Web.Finances.Test;

public class BudgetItemEditDialogTest : BunitContext
{
    private static readonly ProjectIdentification ProjectId = new(1);

    private static readonly UserInfoHeader[] Masters =
    [
        new(new UserIdentification(1), new UserDisplayName("Иван Мастеров", null), null),
        new(new UserIdentification(2), new UserDisplayName("Марья Мастериха", null), null),
    ];

    public BudgetItemEditDialogTest()
    {
        Services.AddSingleton<IMasterClient>(new FakeMasterClient(Masters));
        _ = AddBunitPersistentComponentState();
        Services.AddScoped<SelectorListCache>();
        Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        JSInterop.Mode = JSRuntimeMode.Loose;
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
    }

    [Fact]
    public void RendersFormFields()
    {
        var cut = RenderDialog();

        cut.FindAll("input[type=text]").Count.ShouldBe(2); // название и категория
        cut.FindAll("input[type=number]").Count.ShouldBe(4); // план и факт: количество и цена
        cut.Find("input[type=date]");
        cut.Find("textarea");
        cut.Find("details.join-typed-selector"); // селектор мастера
    }

    [Fact]
    public void CategoryFieldRendersSuggestionsAsDatalist()
    {
        string[] suggestions = ["Аренда базы", "Аренда базы\\Жилые корпуса", "Транспорт"];
        var cut = RenderDialog(categorySuggestions: suggestions);

        var dataList = cut.Find("datalist");
        dataList.Id.ShouldNotBeNullOrWhiteSpace();
        cut.FindAll("datalist option")
            .Select(option => option.GetAttribute("value"))
            .ShouldBe(suggestions);
        // Поле категории привязано к этому datalist атрибутом list (первый input — название)
        cut.FindAll("input[type=text]")[1].GetAttribute("list").ShouldBe(dataList.Id);
    }

    [Fact]
    public void CreateModeCaptionAndAddButton()
    {
        var cut = RenderDialog();
        _ = cut.InvokeAsync(() => cut.Instance.ShowAsync(new BudgetItemEditViewModel(), state: null));

        cut.Find(".join-dialog__caption").TextContent.Trim().ShouldBe("Новый расход");
        FooterButtons(cut)[0].TextContent.Trim().ShouldBe("Добавить");
    }

    [Fact]
    public void EditModeCaptionSaveButtonAndStateBadge()
    {
        var cut = RenderDialog();
        var model = new BudgetItemEditViewModel
        {
            BudgetItemId = new BudgetItemIdentification(ProjectId, 42),
            Name = "Аренда зала",
            CategoryPath = "Аренда базы",
            MasterId = new UserIdentification(1),
            PlannedQuantity = 1,
            PlannedPrice = 100,
        };
        _ = cut.InvokeAsync(() => cut.Instance.ShowAsync(model, BudgetItemStateView.Rejected));

        cut.Find(".join-dialog__caption").TextContent.Trim().ShouldBe("Редактирование расхода"); FooterButtons(cut)[0].TextContent.Trim().ShouldBe("Сохранить");
        cut.Markup.ShouldContain("Удален");
    }

    [Fact]
    public async Task ActualFillsEmptyPlannedFields()
    {
        var cut = RenderDialog();
        var model = new BudgetItemEditViewModel();
        var task = cut.InvokeAsync(() => cut.Instance.ShowAsync(model, state: null));

        FillRequiredTextFields(cut);
        SelectMaster(cut, "Марья Мастериха");
        cut.FindAll("input[type=number]")[2].Change("2"); // факт количество
        cut.FindAll("input[type=number]")[3].Change("1400"); // факт цена

        // Плановые поля подставились из факта прямо в форме
        cut.FindAll("input[type=number]")[0].GetAttribute("value").ShouldBe("2"); // план количество
        cut.FindAll("input[type=number]")[1].GetAttribute("value").ShouldBe("1400"); // план цена

        await SubmitAsync(cut);

        var saved = await task;
        saved.ShouldNotBeNull();
        saved.PlannedQuantity.ShouldBe(2);
        saved.PlannedPrice.ShouldBe(1400);
    }

    [Fact]
    public async Task ActualDoesNotOverwriteFilledPlan()
    {
        var cut = RenderDialog();
        var model = new BudgetItemEditViewModel { PlannedQuantity = 3, PlannedPrice = 500 };
        var task = cut.InvokeAsync(() => cut.Instance.ShowAsync(model, state: null));

        FillRequiredTextFields(cut);
        SelectMaster(cut, "Марья Мастериха");
        cut.FindAll("input[type=number]")[2].Change("2");
        cut.FindAll("input[type=number]")[3].Change("1400");

        cut.FindAll("input[type=number]")[0].GetAttribute("value").ShouldBe("3");
        cut.FindAll("input[type=number]")[1].GetAttribute("value").ShouldBe("500");

        await SubmitAsync(cut);

        var saved = await task;
        saved.ShouldNotBeNull();
        saved.PlannedQuantity.ShouldBe(3);
        saved.PlannedPrice.ShouldBe(500);
    }

    [Fact]
    public async Task LaterActualChangeDoesNotOverwritePlanFilledFromActual()
    {
        var cut = RenderDialog();
        var model = new BudgetItemEditViewModel();
        var task = cut.InvokeAsync(() => cut.Instance.ShowAsync(model, state: null));

        FillRequiredTextFields(cut);
        SelectMaster(cut, "Марья Мастериха");
        cut.FindAll("input[type=number]")[0].Change("1"); // плановое количество — вручную
        cut.FindAll("input[type=number]")[3].Change("1400"); // план цены заполнился из факта
        cut.FindAll("input[type=number]")[3].Change("2000"); // факт изменили — план не перезаписываем

        cut.FindAll("input[type=number]")[1].GetAttribute("value").ShouldBe("1400");

        await SubmitAsync(cut);

        var saved = await task;
        saved.ShouldNotBeNull();
        saved.PlannedPrice.ShouldBe(1400);
    }

    [Fact]
    public async Task CancelReturnsNull()
    {
        var cut = RenderDialog();
        var task = cut.InvokeAsync(() => cut.Instance.ShowAsync(new BudgetItemEditViewModel(), state: null));

        FooterButtons(cut)[1].TextContent.Trim().ShouldBe("Отменить");
        await FooterButtons(cut)[1].ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
        await cut.Find("dialog").TriggerEventAsync("onclose", EventArgs.Empty);

        (await task).ShouldBeNull();
    }

    [Fact]
    public async Task SubmittingEmptyFormHighlightsRequiredFields()
    {
        var cut = RenderDialog();
        var task = cut.InvokeAsync(() => cut.Instance.ShowAsync(new BudgetItemEditViewModel(), state: null));
        cut.FindAll(".validation-message").ShouldBeEmpty();

        await FooterButtons(cut)[0].ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        // Количества среди ошибок нет: у новой статьи пустое — это единица
        cut.FindAll(".validation-message").Select(message => message.TextContent).ShouldBe(
            ["Укажите название", "Укажите категорию", "Выберите мастера", "Укажите плановую цену"]);
        cut.FindAll("input[type=text][aria-invalid=true]").Count.ShouldBe(2);
        cut.Find("details.join-typed-selector").ClassList.ShouldContain("join-typed-selector--invalid");
        cut.FindAll("input[type=number]")[1].GetAttribute("aria-invalid").ShouldBe("true");
        task.IsCompleted.ShouldBeFalse();
    }

    [Fact]
    public async Task FirstActualPriceOfExistingItemTakesPlannedQuantity_ErasedQuantityIsError()
    {
        var cut = RenderDialog();
        var model = new BudgetItemEditViewModel
        {
            BudgetItemId = new BudgetItemIdentification(ProjectId, 42),
            Name = "Аренда зала",
            CategoryPath = "Аренда базы",
            MasterId = new UserIdentification(1),
            PlannedQuantity = 5,
            PlannedPrice = 100,
        };
        _ = cut.InvokeAsync(() => cut.Instance.ShowAsync(model, BudgetItemStateView.Approved));

        cut.FindAll("input[type=number]")[3].Change("480");
        cut.FindAll("input[type=number]")[2].GetAttribute("value").ShouldBe("5");

        cut.FindAll("input[type=number]")[2].Change("");
        cut.FindAll("input[type=number]")[3].Change("490");
        await FooterButtons(cut)[0].ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        model.ActualQuantity.ShouldBeNull();
        cut.FindAll(".validation-message").Select(message => message.TextContent).ShouldBe(["Укажите фактическое количество"]);

        // Стёрли и цену — факта нет, ошибка у количества уходит вместе с ней
        cut.FindAll("input[type=number]")[3].Change("");
        cut.FindAll(".validation-message").ShouldBeEmpty();
    }

    /// <summary>Подстановка заполняет только пустое количество: ошибочный ввод остаётся ошибкой.</summary>
    [Theory]
    [InlineData(2, 3, "480")] // ошибка в количестве факта, затем цена факта
    [InlineData(0, 2, "3")] // ошибка в плановом количестве, затем количество факта
    public void FillingDoesNotReplaceInvalidQuantity(int invalidInput, int nextInput, string nextValue)
    {
        var cut = RenderDialog();
        _ = cut.InvokeAsync(() => cut.Instance.ShowAsync(new BudgetItemEditViewModel { PlannedQuantity = 5 }, state: null));

        cut.FindAll("input[type=number]")[invalidInput].Change("2.5");
        cut.FindAll("input[type=number]")[nextInput].Change(nextValue);

        cut.FindAll("input[type=number]")[invalidInput].GetAttribute("value").ShouldBe("2.5");
        cut.FindAll(".validation-message").Select(message => message.TextContent).ShouldContain("Укажите количество целым числом");
    }

    [Fact]
    public void ErasedFactLeavesNoErrorBeforeSubmit()
    {
        var cut = RenderDialog();
        var model = new BudgetItemEditViewModel { Name = "Аренда", CategoryPath = "База", MasterId = new UserIdentification(1), PlannedQuantity = 1, PlannedPrice = 100 };
        _ = cut.InvokeAsync(() => cut.Instance.ShowAsync(model, state: null));

        cut.FindAll("input[type=number]")[2].Change("3");
        cut.FindAll("input[type=number]")[3].Change("100");
        cut.FindAll("input[type=number]")[3].Change("");
        cut.FindAll(".validation-message").Select(message => message.TextContent).ShouldBe(["Укажите фактическую цену"]);

        cut.FindAll("input[type=number]")[2].Change("");
        cut.FindAll(".validation-message").ShouldBeEmpty();
    }

    [Fact]
    public async Task FractionalQuantityOfNewItemIsErrorNotOne()
    {
        var cut = RenderDialog();
        var model = new BudgetItemEditViewModel { Name = "Аренда", CategoryPath = "База", MasterId = new UserIdentification(1), PlannedPrice = 100 };
        _ = cut.InvokeAsync(() => cut.Instance.ShowAsync(model, state: null));

        cut.FindAll("input[type=number]")[0].Change("2.5");
        await FooterButtons(cut)[0].ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        cut.FindAll(".validation-message").Select(message => message.TextContent).ShouldBe(["Укажите количество целым числом"]);
    }

    [Fact]
    public void CreateModeRendersAddAnotherCheckbox()
    {
        var cut = RenderDialog();
        _ = cut.InvokeAsync(() => cut.Instance.ShowAsync(new BudgetItemEditViewModel(), state: null));

        cut.FindAll("dialog input[type=checkbox]").Count.ShouldBe(1);
    }

    [Fact]
    public void EditModeHidesAddAnotherCheckbox()
    {
        var cut = RenderDialog();
        var model = new BudgetItemEditViewModel { BudgetItemId = new BudgetItemIdentification(ProjectId, 42) };
        _ = cut.InvokeAsync(() => cut.Instance.ShowAsync(model, BudgetItemStateView.Proposed));

        cut.FindAll("dialog input[type=checkbox]").ShouldBeEmpty();
    }

    [Fact]
    public void TogglingCheckboxInvokesAddAnotherChanged()
    {
        bool? captured = null;
        var cut = Render<BudgetItemEditDialog>(p => p
            .Add(x => x.ProjectId, ProjectId)
            .Add(x => x.AddAnotherChanged, EventCallback.Factory.Create<bool>(this, v => captured = v)));
        _ = cut.InvokeAsync(() => cut.Instance.ShowAsync(new BudgetItemEditViewModel(), state: null));

        cut.Find("dialog input[type=checkbox]").Change(true);

        captured.ShouldBe(true);
    }

    [Fact]
    public void IncomeCreateModeUsesIncomeCaptions()
    {
        var cut = RenderDialog(kind: BudgetItemKind.Income);
        _ = cut.InvokeAsync(() => cut.Instance.ShowAsync(new BudgetItemEditViewModel(), state: null));

        cut.Find(".join-dialog__caption").TextContent.Trim().ShouldBe("Новый доход");
        cut.Markup.ShouldContain("Продолжить добавлять доходы");
        cut.Markup.ShouldContain("Спонсоры\\Магазины");
        cut.Markup.ShouldNotContain("расход");
    }

    [Fact]
    public void IncomeEditModeShowsIncomeStatus()
    {
        var cut = RenderDialog(kind: BudgetItemKind.Income);
        var model = new BudgetItemEditViewModel
        {
            BudgetItemId = new BudgetItemIdentification(ProjectId, 42),
            PlannedQuantity = 1,
            PlannedPrice = 100,
            ActualQuantity = 1,
            ActualPrice = 100,
        };
        _ = cut.InvokeAsync(() => cut.Instance.ShowAsync(model, BudgetItemStateView.Approved));

        cut.Find(".join-dialog__caption").TextContent.Trim().ShouldBe("Редактирование дохода");
        cut.Find("span.join-badge").TextContent.Trim().ShouldBe("Получен");
    }

    [Fact]
    public async Task WithoutMasterChoiceHidesSelectorAndKeepsPresetMaster()
    {
        // Мастер без права на деньги создаёт доход только на себя: выбора нет, мастера ставит страница
        var cut = RenderDialog(kind: BudgetItemKind.Income, canChooseMaster: false);
        var model = new BudgetItemEditViewModel { MasterId = new UserIdentification(2) };
        var task = cut.InvokeAsync(() => cut.Instance.ShowAsync(model, state: null));

        cut.FindAll("details.join-typed-selector").ShouldBeEmpty();

        FillRequiredTextFields(cut);
        cut.FindAll("input[type=number]")[0].Change("1");
        cut.FindAll("input[type=number]")[1].Change("5000");
        await SubmitAsync(cut);

        var saved = await task;
        saved.ShouldNotBeNull();
        saved.MasterId.ShouldBe(new UserIdentification(2));
    }

    private static IReadOnlyList<AngleSharp.Dom.IElement> FooterButtons(IRenderedComponent<BudgetItemEditDialog> cut)
        => cut.FindAll(".join-dialog__footer button");

    private static async Task SubmitAsync(IRenderedComponent<BudgetItemEditDialog> cut)
    {
        await FooterButtons(cut)[0].ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
        await cut.Find("dialog").TriggerEventAsync("onclose", EventArgs.Empty);
    }

    private static void FillRequiredTextFields(IRenderedComponent<BudgetItemEditDialog> cut)
    {
        cut.FindAll("input[type=text]")[0].Change("Аренда зала");
        cut.FindAll("input[type=text]")[1].Change("Аренда базы\\Жилые корпуса");
    }

    private static void SelectMaster(IRenderedComponent<BudgetItemEditDialog> cut, string displayName)
    {
        var item = cut.FindAll("details.join-typed-selector .join-typed-selector__item")
            .Single(i => i.QuerySelector(".join-typed-selector__text")!.TextContent.Trim() == displayName);
        item.QuerySelector("input")!.Change(true);
    }

    private IRenderedComponent<BudgetItemEditDialog> RenderDialog(
        IReadOnlyCollection<string>? categorySuggestions = null,
        BudgetItemKind kind = BudgetItemKind.Expense,
        bool canChooseMaster = true)
        => Render<BudgetItemEditDialog>(p => p
            .Add(x => x.Kind, kind)
            .Add(x => x.ProjectId, ProjectId)
            .Add(x => x.CanChooseMaster, canChooseMaster)
            .Add(x => x.CategorySuggestions, categorySuggestions));

    private sealed class FakeMasterClient(UserInfoHeader[] masters) : IMasterClient
    {
        public Task<List<UserInfoHeader>> GetMasters(int projectId) => Task.FromResult(masters.ToList());
    }
}
