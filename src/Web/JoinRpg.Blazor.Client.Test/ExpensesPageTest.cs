using Bunit;
using JoinRpg.Blazor.Client.ApiClients;
using JoinRpg.Blazor.Client.Expenses;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.PrimitiveTypes.Users;
using JoinRpg.Common.WebComponents;
using JoinRpg.DomainTypes.Finances;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Web.Finances.BudgetItems;
using JoinRpg.Web.Finances.Expenses;
using JoinRpg.Web.ProjectCommon;
using JoinRpg.Web.ProjectCommon.CurrentUser;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Xunit;

namespace JoinRpg.Blazor.Client.Test;

public class ExpensesPageTest : BunitContext
{
    private static readonly ProjectIdentification ProjectId = new(1);

    private static readonly BudgetItemViewModel Expense = new(
        new BudgetItemIdentification(ProjectId, 1),
        "Аренда зала",
        "Аренда базы\\Жилые корпуса",
        PlannedQuantity: 2,
        PlannedPrice: 1500,
        ActualQuantity: null,
        ActualPrice: null,
        OccurredAt: null,
        State: BudgetItemStateView.Proposed,
        MasterName: "Иван Мастеров",
        CreatedByName: "Иван Мастеров");

    private static readonly UserInfoHeader[] Masters =
    [
        new(new UserIdentification(42), new UserDisplayName("Иван Мастеров", null), null),
    ];

    private readonly FakeExpensesClient expensesClient = new([Expense]);

    // Текущий пользователь и права приходят со страницей; по умолчанию — мастер без права на деньги
    private readonly CurrentUserState currentUserState = new() { User = new(new UserIdentification(1), new UserDisplayName("Текущий Мастер", null), null) };

    private readonly CurrentProjectAccessState projectAccess = new() { Access = new(ProjectId, [Permission.None]) };

    public ExpensesPageTest()
    {
        Services.AddSingleton<IExpensesClient>(expensesClient);
        Services.AddSingleton<IMasterClient>(new FakeMasterClient(Masters));
        Services.AddSingleton<IUriLocator<UserLinkViewModel>>(new FakeUserLinkLocator());
        Services.AddSingleton(currentUserState);
        Services.AddSingleton(projectAccess);
        _ = AddBunitPersistentComponentState();
        Services.AddScoped<SelectorListCache>();
        Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        JSInterop.Mode = JSRuntimeMode.Loose;
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
    }

    [Fact]
    public void NewExpenseFormDefaultsOccurredAtToToday()
    {
        var cut = Render<ExpensesPage>(p => p.Add(x => x.ProjectId, ProjectId));

        ClickButton(cut, "Новый расход");

        var today = DateOnly.FromDateTime(DateTime.Today).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        cut.Find("dialog input[name=OccurredAt]").GetAttribute("value").ShouldBe(today);
    }

    [Fact]
    public async Task CreateQueryParamOpensDialogAutomaticallyAndThenCleansAddress()
    {
        // Кнопка «Новый расход» на сводке по деньгам ведёт на expenses?create=1
        var navigationManager = Services.GetRequiredService<NavigationManager>();
        navigationManager.NavigateTo("http://localhost/1/money/expenses?create=1");
        var cut = Render<ExpensesPage>(p => p.Add(x => x.ProjectId, ProjectId));

        // Диалог создания открылся без клика: дата предзаполнена, а не пустая
        var today = DateOnly.FromDateTime(DateTime.Today).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        cut.WaitForAssertion(() => cut.Find("dialog input[name=OccurredAt]").GetAttribute("value").ShouldBe(today));

        await CancelDialogAsync(cut);

        // Параметр выполнил задачу: адрес очищен через history.replaceState (остров без
        // Router: NavigationManager.NavigateTo перезагрузил бы страницу)
        JSInterop.VerifyInvoke("history.replaceState");
    }

    [Fact]
    public void LoadRefusalShowsReasonInsteadOfPage()
    {
        expensesClient.LoadFailure = new ServerProblemException("Недостаточно прав для этого действия");

        var cut = Render<ExpensesPage>(p => p.Add(x => x.ProjectId, ProjectId));

        cut.Find("[role=alert]").TextContent.ShouldContain("Не удалось загрузить: Недостаточно прав для этого действия");
        cut.FindAll("button").ShouldBeEmpty();
    }

    [Fact]
    public async Task CreateQueryParamOpensDialogAfterAsyncLoad()
    {
        // Регрессия: при живой загрузке первые рендеры — JoinLoadingMessage, диалога в
        // разметке нет. Автооткрытие не падает с NullReferenceException и дожидается
        // рендера, где диалог реально есть.
        expensesClient.AsyncLoad = true;
        var navigationManager = Services.GetRequiredService<NavigationManager>();
        navigationManager.NavigateTo("http://localhost/1/money/expenses?create=1");
        var cut = Render<ExpensesPage>(p => p.Add(x => x.ProjectId, ProjectId));

        var today = DateOnly.FromDateTime(DateTime.Today).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        cut.WaitForAssertion(() => cut.Find("dialog input[name=OccurredAt]").GetAttribute("value").ShouldBe(today));

        await CancelDialogAsync(cut);
        JSInterop.VerifyInvoke("history.replaceState");
    }

    [Fact]
    public async Task EditButtonDoesNotStuckInProgressAfterCancel()
    {
        var cut = Render<ExpensesPage>(p => p.Add(x => x.ProjectId, ProjectId));

        ClickEditButton(cut);
        DialogCaption(cut).ShouldBe("Редактирование расхода");

        await CancelDialogAsync(cut);

        // Регрессия: после отмены кнопка «Править» зависала в состоянии прогресса
        // (JoinButton.AutoProgress) и переставала реагировать на клики. Закрытие диалога
        // в разметке не видно (видимость управляется JS), поэтому проверяем кнопку.
        var editButton = FindEditButton(cut);
        editButton.HasAttribute("disabled").ShouldBeFalse();
        editButton.InnerHtml.ShouldNotContain("#hourglass"); // иконка прогресса

        ClickEditButton(cut);
        DialogCaption(cut).ShouldBe("Редактирование расхода");
    }

    [Fact]
    public void RowWithoutAvailableActionsRendersNoButtonGroup()
    {
        // Расход не мой и нет права на деньги — ни одной кнопки действия,
        // пустая JoinButtonGroup не должна оставлять пустой div в строке.
        // Группа кнопок в шапке страницы (Новый расход / Скачать Excel) не считается —
        // проверяем только строки таблицы.
        expensesClient.MyExpenses = [];
        var cut = Render<ExpensesPage>(p => p.Add(x => x.ProjectId, ProjectId));

        cut.FindAll("tr div[role=group]").ShouldBeEmpty();
    }

    [Fact]
    public void NewExpenseFormPrefillsCurrentUserAsMaster()
    {
        SetCurrentUser(Masters[0]);
        var cut = Render<ExpensesPage>(p => p.Add(x => x.ProjectId, ProjectId));

        ClickButton(cut, "Новый расход");

        // Мастер по умолчанию — текущий пользователь: на переключателе выбрано его имя, а не «(нет)»
        cut.Find("dialog details.join-typed-selector summary .join-typed-selector__value").TextContent.Trim().ShouldBe("Иван Мастеров");
    }

    [Fact]
    public void NewExpenseFormDefaultsOccurredAtToLatestExpenseDate()
    {
        expensesClient.Expenses =
        [
            Expense with { OccurredAt = new DateOnly(2026, 10, 1) },
            Expense with { BudgetItemId = new BudgetItemIdentification(ProjectId, 2), Name = "Свежий расход", OccurredAt = new DateOnly(2026, 11, 5) },
            Expense with { BudgetItemId = new BudgetItemIdentification(ProjectId, 3), Name = "Расход без даты", OccurredAt = null },
        ];
        var cut = Render<ExpensesPage>(p => p.Add(x => x.ProjectId, ProjectId));

        ClickButton(cut, "Новый расход");

        // Дата по умолчанию — максимальный OccurredAt среди расходов (расходы без даты пропускаются)
        cut.Find("dialog input[name=OccurredAt]").GetAttribute("value").ShouldBe("2026-11-05");
    }

    [Fact]
    public void NewExpenseFormOnEmptyProjectDefaultsOccurredAtToToday()
    {
        expensesClient.Expenses = [];
        var cut = Render<ExpensesPage>(p => p.Add(x => x.ProjectId, ProjectId));

        // Регрессия: на пустом проекте клик «Новый расход» не падает, дата — сегодня
        ClickButton(cut, "Новый расход");

        DialogCaption(cut).ShouldBe("Новый расход"); // диалог открылся
        var today = DateOnly.FromDateTime(DateTime.Today).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        cut.Find("dialog input[name=OccurredAt]").GetAttribute("value").ShouldBe(today);
    }

    [Fact]
    public void SpendButtonVisibleOnlyForExpenseWithoutActual()
    {
        expensesClient.Expenses =
        [
            Expense, // факта нет
            Expense with
            {
                BudgetItemId = new BudgetItemIdentification(ProjectId, 2),
                Name = "Расход с фактом",
                ActualQuantity = 1,
                ActualPrice = 500,
                OccurredAt = new DateOnly(2026, 11, 1),
            },
        ];
        var cut = Render<ExpensesPage>(p => p.Add(x => x.ProjectId, ProjectId));

        var rowWithoutActual = cut.FindAll("tr").Single(row => row.TextContent.Contains("Аренда зала"));
        rowWithoutActual.QuerySelectorAll("button").Any(button => button.TextContent.Trim() == "Потратил").ShouldBeTrue();
        var rowWithActual = cut.FindAll("tr").Single(row => row.TextContent.Contains("Расход с фактом"));
        rowWithActual.QuerySelectorAll("button").Any(button => button.TextContent.Trim() == "Потратил").ShouldBeFalse();
    }

    [Fact]
    public void SpendButtonOpensDialogWithActualFilledFromPlan()
    {
        var cut = Render<ExpensesPage>(p => p.Add(x => x.ProjectId, ProjectId));

        ClickButton(cut, "Потратил");

        DialogCaption(cut).ShouldBe("Редактирование расхода");
        // Факт предзаполнен из плана (2 × 1500)
        var numberInputs = cut.FindAll("dialog input[type=number]");
        numberInputs[2].GetAttribute("value").ShouldBe("2"); // факт количество
        numberInputs[3].GetAttribute("value").ShouldBe("1500"); // факт цена
    }

    [Fact]
    public void ExportLinkPresentAndButtonsStayVisibleWhenDialogOpened()
    {
        var cut = Render<ExpensesPage>(p => p.Add(x => x.ProjectId, ProjectId));

        FindExportLink(cut).GetAttribute("href").ShouldBe("/webapi/1/expenses/export?export=xlsx");

        ClickEditButton(cut);

        // Диалог открылся поверх грида: кнопки страницы никуда не пропадают
        DialogCaption(cut).ShouldBe("Редактирование расхода");
        FindExportLink(cut);
        cut.FindAll("button").Single(button => button.TextContent.Trim() == "Новый расход");
    }

    [Fact]
    public void DeclineApprovedButtonVisibleOnlyForMoneyMaster()
    {
        expensesClient.Expenses = [Expense with { State = BudgetItemStateView.Approved }];

        var playerCut = Render<ExpensesPage>(p => p.Add(x => x.ProjectId, ProjectId));
        var playerRow = playerCut.FindAll("tr").Single(row => row.TextContent.Contains("Аренда зала"));
        playerRow.QuerySelectorAll("button").Any(button => button.TextContent.Trim() == "Отклонить").ShouldBeFalse();

        GrantMoneyRights();
        var masterCut = Render<ExpensesPage>(p => p.Add(x => x.ProjectId, ProjectId));
        var masterRow = masterCut.FindAll("tr").Single(row => row.TextContent.Contains("Аренда зала"));
        masterRow.QuerySelectorAll("button")
            .Any(button => button.Closest("dialog") is null && button.TextContent.Trim() == "Отклонить").ShouldBeTrue();
    }

    [Fact]
    public void ApproveAndRejectButtonsVisibleOnlyWithMoneyRights()
    {
        var withoutRights = Render<ExpensesPage>(p => p.Add(x => x.ProjectId, ProjectId));
        RowButtons(withoutRights, "Аренда зала").ShouldNotContain("Одобрить");
        RowButtons(withoutRights, "Аренда зала").ShouldNotContain("Отклонить");

        GrantMoneyRights();
        var withRights = Render<ExpensesPage>(p => p.Add(x => x.ProjectId, ProjectId));
        RowButtons(withRights, "Аренда зала").ShouldContain("Одобрить");
        RowButtons(withRights, "Аренда зала").ShouldContain("Отклонить");
    }

    [Fact]
    public void MoneyRightsInOtherProjectDoNotAllowApproval()
    {
        projectAccess.Access = new(new ProjectIdentification(2), [Permission.None, Permission.CanManageMoney]);
        var cut = Render<ExpensesPage>(p => p.Add(x => x.ProjectId, ProjectId));

        RowButtons(cut, "Аренда зала").ShouldNotContain("Одобрить");
    }

    [Fact]
    public async Task DeclineApprovedExpenseCancelLeavesExpenseUntouched()
    {
        GrantMoneyRights();
        expensesClient.Expenses = [Expense with { State = BudgetItemStateView.Approved }];
        var cut = Render<ExpensesPage>(p => p.Add(x => x.ProjectId, ProjectId));

        var row = cut.FindAll("tr").Single(row => row.TextContent.Contains("Аренда зала"));
        // Клик синхронный: обработчик кнопки ждёт закрытия диалога
        row.QuerySelectorAll("button")
            .Single(button => button.Closest("dialog") is null && button.TextContent.Trim() == "Отклонить")
            .Click();

        var confirmDialog = cut.FindAll("dialog").Single(dialog => dialog.TextContent.Contains("Отклонить расход «Аренда зала»?"));
        var cancelButton = confirmDialog.QuerySelectorAll(".join-dialog__footer button")[1];
        await cancelButton.ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
        await confirmDialog.TriggerEventAsync("onclose", EventArgs.Empty);

        expensesClient.Rejected.ShouldBeNull();
    }

    [Fact]
    public async Task DeclineApprovedExpenseConfirmsAndRejects()
    {
        GrantMoneyRights();
        expensesClient.Expenses =
        [
            Expense with { State = BudgetItemStateView.Approved },
            Expense with { BudgetItemId = new BudgetItemIdentification(ProjectId, 2), Name = "Свежий расход", State = BudgetItemStateView.Approved },
        ];
        var cut = Render<ExpensesPage>(p => p.Add(x => x.ProjectId, ProjectId));

        var row = cut.FindAll("tr").Single(row => row.TextContent.Contains("Аренда зала"));
        // AutoConfirm-диалог кнопки рендерится внутри строки — его кнопки не считаются.
        // Клик синхронный: обработчик кнопки ждёт закрытия диалога.
        row.QuerySelectorAll("button")
            .Single(button => button.Closest("dialog") is null && button.TextContent.Trim() == "Отклонить")
            .Click();

        // BudgetItemEditDialog всегда присутствует в разметке, а подтверждение — у каждой
        // кнопки «Отклонить»: ищем диалог по полному тексту сообщения
        var confirmDialog = cut.FindAll("dialog").Single(dialog => dialog.TextContent.Contains("Отклонить расход «Аренда зала»?"));

        var confirmButton = confirmDialog.QuerySelectorAll(".join-dialog__footer button")[0];
        await confirmButton.ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
        await confirmDialog.TriggerEventAsync("onclose", EventArgs.Empty);

        cut.WaitForAssertion(() => expensesClient.Rejected.ShouldBe(Expense.BudgetItemId));
    }

    [Fact]
    public async Task AfterApproveNoButtonStaysInProgress()
    {
        // Одобряем расход из второй строки: он уезжает наверх, а на его место встаёт соседний
        // предложенный расход с такими же кнопками. Строки грида не привязаны к расходам —
        // «Одобрить» соседа не должна унаследовать прогресс от одобренного.
        GrantMoneyRights();
        expensesClient.Expenses =
        [
            Expense with { BudgetItemId = new BudgetItemIdentification(ProjectId, 2), Name = "Свежий расход" },
            Expense,
        ];
        var cut = Render<ExpensesPage>(p => p.Add(x => x.ProjectId, ProjectId));

        cut.FindAll("tr").Single(row => row.TextContent.Contains("Аренда зала"))
            .QuerySelectorAll("button")
            .Single(button => button.Closest("dialog") is null && button.TextContent.Trim() == "Одобрить")
            .Click();
        var confirmDialog = cut.FindAll("dialog").Single(dialog => dialog.TextContent.Contains("Одобрить расход «Аренда зала»?"));
        await confirmDialog.QuerySelectorAll(".join-dialog__footer button")[0].ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
        await confirmDialog.TriggerEventAsync("onclose", EventArgs.Empty);

        cut.WaitForAssertion(() => cut.FindAll("tr")[1].TextContent.ShouldContain("Аренда зала"));
        // Кнопка снимает прогресс после завершения обработчика, следующим рендером после грида — ждём его
        cut.WaitForAssertion(() =>
        {
            ButtonsInProgress(cut).ShouldBeEmpty();
            RowButtons(cut, "Свежий расход").ShouldContain("Одобрить");
        });
    }

    [Fact]
    public async Task SaveSendsFilledModelToServer()
    {
        var cut = Render<ExpensesPage>(p => p.Add(x => x.ProjectId, ProjectId));

        ClickButton(cut, "Новый расход");
        var dialog = cut.Find("dialog");
        dialog.QuerySelectorAll("input[type=text]")[0].Change("Аренда зала");
        dialog.QuerySelectorAll("input[type=text]")[1].Change("Аренда базы\\Жилые корпуса");
        SelectMaster(cut, "Иван Мастеров");
        dialog.QuerySelectorAll("input[type=number]")[2].Change("2"); // факт количество
        dialog.QuerySelectorAll("input[type=number]")[3].Change("1400"); // факт цена

        await SubmitDialogAsync(cut);

        cut.WaitForAssertion(() =>
        {
            expensesClient.Created.ShouldNotBeNull();
            expensesClient.Created.Name.ShouldBe("Аренда зала");
            expensesClient.Created.CategoryPath.ShouldBe("Аренда базы\\Жилые корпуса");
            expensesClient.Created.MasterId.ShouldBe(new UserIdentification(42));
            // План подставился из факта
            expensesClient.Created.PlannedQuantity.ShouldBe(2);
            expensesClient.Created.PlannedPrice.ShouldBe(1400);
        });
    }

    [Fact]
    public async Task SaveFailureShowsErrorOnPage()
    {
        var cut = Render<ExpensesPage>(p => p.Add(x => x.ProjectId, ProjectId));

        ClickButton(cut, "Новый расход");
        var dialog = cut.Find("dialog");
        dialog.QuerySelectorAll("input[type=text]")[0].Change("Аренда зала");
        dialog.QuerySelectorAll("input[type=text]")[1].Change("Аренда базы\\Жилые корпуса");
        SelectMaster(cut, "Иван Мастеров");
        dialog.QuerySelectorAll("input[type=number]")[2].Change("2"); // факт количество
        dialog.QuerySelectorAll("input[type=number]")[3].Change("1400"); // факт цена

        expensesClient.CreateFailure = new ServerProblemException("Нет прав на деньги");
        await SubmitDialogAsync(cut);

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Ошибка: Нет прав на деньги"));

        // Регрессия #6270: диалог не переоткрывается после ошибки — иначе его бэкдроп
        // (native <dialog> в top layer) перекрыл бы алерт на странице. Детектор — повторный
        // сабмит: переоткрытый диалог принял бы его и сохранил модель. Введённые данные
        // при ошибке сервера теряются — осознанное решение владельца.
        expensesClient.CreateFailure = null;
        await SubmitDialogAsync(cut);
        expensesClient.Created.ShouldBeNull();
    }

    [Fact]
    public async Task SaveFailureDoesNotReopenDialogAndShowsErrorOnPage()
    {
        var cut = Render<ExpensesPage>(p => p.Add(x => x.ProjectId, ProjectId));

        ClickButton(cut, "Новый расход");
        var dialog = cut.Find("dialog");
        dialog.QuerySelectorAll("input[type=text]")[0].Change("Аренда зала");
        dialog.QuerySelectorAll("input[type=text]")[1].Change("Аренда базы\\Жилые корпуса");
        SelectMaster(cut, "Иван Мастеров");
        dialog.QuerySelectorAll("input[type=number]")[2].Change("2"); // факт количество
        dialog.QuerySelectorAll("input[type=number]")[3].Change("1400"); // факт цена

        expensesClient.CreateFailure = new ServerProblemException("Нет прав на деньги");
        await SubmitDialogAsync(cut);

        // Ошибка остаётся на странице и видна: диалог закрыт и больше не переоткрывается,
        // иначе его бэкдроп (native <dialog> в top layer) перекрыл бы алерт — баг #6270.
        // Закрытый <dialog> остаётся в DOM — проверяем алерт вне диалога. Сам по себе этот
        // селектор регрессию не ловит (алерт был на странице и раньше): её ловит сабмит ниже.
        cut.WaitForAssertion(() =>
        {
            cut.FindAll(".join-alert--danger")
                .Any(alert => alert.Closest("dialog") is null && alert.TextContent.Contains("Ошибка: Нет прав на деньги"))
                .ShouldBeTrue();
        });

        // Диалог не переоткрыт: повторный «сабмит» того же диалога ни к чему не приводит,
        // даже если серверная ошибка уже ушла
        expensesClient.CreateFailure = null;
        await SubmitDialogAsync(cut);
        expensesClient.Created.ShouldBeNull();
    }

    [Fact]
    public async Task AddAnotherCheckedReopensDialogWithPrefilledFields()
    {
        SetCurrentUser(Masters[0]);
        var cut = Render<ExpensesPage>(p => p.Add(x => x.ProjectId, ProjectId));

        ClickButton(cut, "Новый расход");
        var dialog = cut.Find("dialog");
        dialog.QuerySelectorAll("input[type=text]")[0].Change("Аренда зала");
        dialog.QuerySelectorAll("input[type=text]")[1].Change("Аренда базы\\Жилые корпуса");
        SelectMaster(cut, "Иван Мастеров");
        dialog.QuerySelector("input[type=date]")!.Change("2026-11-01");
        dialog.QuerySelectorAll("input[type=number]")[2].Change("2"); // факт количество
        dialog.QuerySelectorAll("input[type=number]")[3].Change("1400"); // факт цена
        cut.Find("dialog input[type=checkbox]").Change(true); // «Продолжить добавлять расходы»

        await SubmitDialogAsync(cut);

        cut.WaitForAssertion(() => expensesClient.Created.ShouldNotBeNull());
        // Диалог открылся заново (модель заменена): название и суммы пустые,
        // мастер/категория/дата скопированы из сохранённого расхода, галочка осталась.
        cut.WaitForAssertion(() =>
        {
            var reopened = cut.Find("dialog");
            reopened.QuerySelectorAll("input[type=text]")[0].GetAttribute("value").ShouldBeNullOrEmpty(); // название
            reopened.QuerySelectorAll("input[type=text]")[1].GetAttribute("value").ShouldBe("Аренда базы\\Жилые корпуса"); // категория
            reopened.QuerySelector("input[type=date]")!.GetAttribute("value").ShouldBe("2026-11-01");
            foreach (var numberInput in reopened.QuerySelectorAll("input[type=number]"))
            {
                numberInput.GetAttribute("value").ShouldBeNullOrEmpty();
            }
            reopened.QuerySelector("details.join-typed-selector summary .join-typed-selector__value")!.TextContent.Trim().ShouldBe("Иван Мастеров");
            reopened.QuerySelector("input[type=checkbox]")!.HasAttribute("checked").ShouldBeTrue();
        });
    }

    [Fact]
    public async Task AddAnotherUncheckedClosesDialogAfterSave()
    {
        var cut = Render<ExpensesPage>(p => p.Add(x => x.ProjectId, ProjectId));

        ClickButton(cut, "Новый расход");
        var dialog = cut.Find("dialog");
        dialog.QuerySelectorAll("input[type=text]")[0].Change("Аренда зала");
        dialog.QuerySelectorAll("input[type=text]")[1].Change("Аренда базы\\Жилые корпуса");
        SelectMaster(cut, "Иван Мастеров");
        dialog.QuerySelectorAll("input[type=number]")[2].Change("2");
        dialog.QuerySelectorAll("input[type=number]")[3].Change("1400");

        await SubmitDialogAsync(cut);

        cut.WaitForAssertion(() => expensesClient.Created.ShouldNotBeNull());
        // Диалог закрылся: модель не заменялась, введённые данные остались в полях
        cut.Find("dialog").QuerySelectorAll("input[type=text]")[0].GetAttribute("value").ShouldBe("Аренда зала");
    }

    [Fact]
    public async Task EditDoesNotLoopEvenIfAddAnotherLeftChecked()
    {
        SetCurrentUser(Masters[0]);
        var cut = Render<ExpensesPage>(p => p.Add(x => x.ProjectId, ProjectId));

        ClickButton(cut, "Новый расход");
        cut.Find("dialog input[type=checkbox]").Change(true);
        await CancelDialogAsync(cut); // галочка на странице осталась включённой

        ClickEditButton(cut);
        SelectMaster(cut, "Иван Мастеров"); // в фикстуре MasterId нет — без мастера форма невалидна
        await SubmitDialogAsync(cut);

        cut.WaitForAssertion(() => expensesClient.Edited.ShouldNotBeNull());
        // Редактирование не зациклилось: модель не заменялась, название не очищалось
        cut.Find("dialog").QuerySelectorAll("input[type=text]")[0].GetAttribute("value").ShouldBe("Аренда зала");
    }

    private static string DialogCaption(IRenderedComponent<ExpensesPage> cut)
        => cut.Find(".join-dialog__caption").TextContent.Trim();

    private static void ClickButton(IRenderedComponent<ExpensesPage> cut, string label)
        => cut.FindAll("button").Single(button => button.TextContent.Trim() == label).Click();

    private static async Task SubmitDialogAsync(IRenderedComponent<ExpensesPage> cut)
    {
        var footerButtons = cut.FindAll(".join-dialog__footer button");
        await footerButtons[0].ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
        await cut.Find("dialog").TriggerEventAsync("onclose", EventArgs.Empty);
    }

    private static async Task CancelDialogAsync(IRenderedComponent<ExpensesPage> cut)
    {
        var footerButtons = cut.FindAll(".join-dialog__footer button");
        await footerButtons[1].ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
        await cut.Find("dialog").TriggerEventAsync("onclose", EventArgs.Empty);
    }

    private static void SelectMaster(IRenderedComponent<ExpensesPage> cut, string displayName)
    {
        var item = cut.FindAll("dialog details.join-typed-selector .join-typed-selector__item")
            .Single(i => i.QuerySelector(".join-typed-selector__text")!.TextContent.Trim() == displayName);
        item.QuerySelector("input")!.Change(true);
    }

    private static AngleSharp.Dom.IElement FindExportLink(IRenderedComponent<ExpensesPage> cut)
        => cut.FindAll("a").Single(a => a.TextContent.Trim() == "Скачать Excel");

    private static void ClickEditButton(IRenderedComponent<ExpensesPage> cut)
        => FindEditButton(cut).Click();

    private void GrantMoneyRights() => projectAccess.Access = new(ProjectId, [Permission.None, Permission.CanManageMoney]);

    private void SetCurrentUser(UserInfoHeader user) => currentUserState.User = user;

    private static string[] RowButtons(IRenderedComponent<ExpensesPage> cut, string expenseName)
        => [.. cut.FindAll("tr").Single(row => row.TextContent.Contains(expenseName))
            .QuerySelectorAll("button")
            .Where(button => button.Closest("dialog") is null)
            .Select(button => button.TextContent.Trim())];

    /// <summary>Кнопки страницы (вне диалогов) в состоянии прогресса — с иконкой песочных часов.</summary>
    private static string[] ButtonsInProgress(IRenderedComponent<ExpensesPage> cut)
        => [.. cut.FindAll("button")
            .Where(button => button.Closest("dialog") is null && button.QuerySelector("use[href$='#hourglass']") is not null)
            .Select(button => button.TextContent.Trim())];

    private static AngleSharp.Dom.IElement FindEditButton(IRenderedComponent<ExpensesPage> cut)
        => cut.FindAll("button").Single(button => button.TextContent.Trim() == "Изменить");

    private sealed class FakeExpensesClient(BudgetItemViewModel[] expenses) : IExpensesClient
    {
        /// <summary>Все расходы проекта; по умолчанию — из конструктора.</summary>
        public BudgetItemViewModel[] Expenses { get; set; } = expenses;

        /// <summary>Имитировать живую сеть: методы загрузки завершаются через yield,
        /// поэтому OnInitializedAsync страницы не успевает завершиться внутри первого рендера.</summary>
        public bool AsyncLoad { get; set; }

        private static async Task<T> WithOptionalYield<T>(bool asyncLoad, Func<T> value)
        {
            if (asyncLoad)
            {
                await Task.Yield();
            }
            return value();
        }

        /// <summary>Расходы текущего пользователя; null — совпадают с <c>Expenses</c>.</summary>
        public BudgetItemViewModel[]? MyExpenses { get; set; }

        /// <summary>Модель последнего вызова <c>CreateExpense</c>.</summary>
        public BudgetItemEditViewModel? Created { get; private set; }

        /// <summary>Исключение, которое бросит <c>GetExpenses</c>; null — загрузка успешна.</summary>
        public Exception? LoadFailure { get; set; }

        public Task<IReadOnlyList<BudgetItemViewModel>> GetExpenses(ProjectIdentification projectId)
            => LoadFailure is { } failure
                ? Task.FromException<IReadOnlyList<BudgetItemViewModel>>(failure)
                : WithOptionalYield(AsyncLoad, () => (IReadOnlyList<BudgetItemViewModel>)Expenses);

        public Task<IReadOnlyList<BudgetItemViewModel>> GetMyExpenses(ProjectIdentification projectId, UserIdentification? masterId = null)
            => WithOptionalYield(AsyncLoad, () => (IReadOnlyList<BudgetItemViewModel>)(MyExpenses ?? Expenses));

        public Task<IReadOnlyCollection<string>> GetCategoryPathSuggestions(ProjectIdentification projectId)
            => WithOptionalYield(AsyncLoad, () => (IReadOnlyCollection<string>)[]);

        /// <summary>Исключение, которое бросит <c>CreateExpense</c>; null — сохранение успешно.</summary>
        public ServerProblemException? CreateFailure { get; set; }

        public Task<BudgetItemIdentification> CreateExpense(ProjectIdentification projectId, BudgetItemEditViewModel model)
        {
            if (CreateFailure is { } failure)
            {
                return Task.FromException<BudgetItemIdentification>(failure);
            }
            Created = model;
            return Task.FromResult(new BudgetItemIdentification(projectId, 99));
        }

        /// <summary>Модель последнего вызова <c>EditExpense</c>.</summary>
        public BudgetItemEditViewModel? Edited { get; private set; }

        public Task EditExpense(BudgetItemIdentification expenseId, BudgetItemEditViewModel model)
        {
            Edited = model;
            return Task.CompletedTask;
        }

        public Task SetExpenseActual(BudgetItemIdentification expenseId, ExpenseActualDto model)
            => throw new NotSupportedException();

        public Task ApproveExpense(BudgetItemIdentification expenseId, string? comment)
        {
            // Одобренный расход, как только что изменённый, уезжает наверх грида
            var approved = Expenses.Single(expense => expense.BudgetItemId == expenseId) with { State = BudgetItemStateView.Approved };
            Expenses = [approved, .. Expenses.Where(expense => expense.BudgetItemId != expenseId)];
            return Task.CompletedTask;
        }

        /// <summary>Id расхода из последнего вызова <c>RejectExpense</c>; null — вызова не было.</summary>
        public BudgetItemIdentification? Rejected { get; private set; }

        public Task RejectExpense(BudgetItemIdentification expenseId, string? comment)
        {
            Rejected = expenseId;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeMasterClient(UserInfoHeader[] masters) : IMasterClient
    {
        public Task<List<UserInfoHeader>> GetMasters(int projectId) => Task.FromResult(masters.ToList());
    }

    private sealed class FakeUserLinkLocator : IUriLocator<UserLinkViewModel>
    {
        public Uri GetUri(UserLinkViewModel target) => new($"https://example.org/user/{target.UserId}");
    }
}
