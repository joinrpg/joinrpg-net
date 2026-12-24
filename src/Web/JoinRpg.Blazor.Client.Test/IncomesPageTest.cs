using Bunit;
using JoinRpg.Blazor.Client.ApiClients;
using JoinRpg.Blazor.Client.Incomes;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.PrimitiveTypes.Users;
using JoinRpg.Common.WebComponents;
using JoinRpg.DomainTypes.Finances;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Web.Finances.BudgetItems;
using JoinRpg.Web.Finances.Incomes;
using JoinRpg.Web.ProjectCommon;
using JoinRpg.Web.ProjectCommon.CurrentUser;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Xunit;

namespace JoinRpg.Blazor.Client.Test;

/// <summary>
/// Страница «Доходы»: действия по правам ADR033 §4. Без права на деньги — «Новый доход» только на себя
/// и «Получил» у своих доходов без факта; «Изменить» и «Удалить» — только с правом на деньги;
/// у удалённых доходов действий нет; «Одобрить/Отклонить» у доходов нет вовсе.
/// Текущий пользователь и право на деньги — из состояния страницы (<see cref="CurrentUserState"/>,
/// <see cref="CurrentProjectAccessState"/>), а не из ручек.
/// </summary>
public class IncomesPageTest : BunitContext
{
    private static readonly ProjectIdentification ProjectId = new(1);

    private static readonly UserIdentification Me = new(42);

    private static readonly UserIdentification OtherMaster = new(43);

    private static readonly BudgetItemViewModel MyPlannedIncome = new(
        new BudgetItemIdentification(ProjectId, 1),
        "Мой спонсор",
        "Спонсоры",
        PlannedQuantity: 1,
        PlannedPrice: 10000,
        ActualQuantity: null,
        ActualPrice: null,
        OccurredAt: new DateOnly(2026, 3, 1),
        State: BudgetItemStateView.Approved,
        MasterName: "Иван Мастеров",
        CreatedByName: "Иван Мастеров",
        MasterId: Me);

    private static readonly BudgetItemViewModel OthersPlannedIncome = MyPlannedIncome with
    {
        BudgetItemId = new BudgetItemIdentification(ProjectId, 2),
        Name = "Чужой грант",
        MasterName = "Марья Мастериха",
        MasterId = OtherMaster,
    };

    private static readonly BudgetItemViewModel MyReceivedIncome = MyPlannedIncome with
    {
        BudgetItemId = new BudgetItemIdentification(ProjectId, 3),
        Name = "Полученный мерч",
        ActualQuantity = 1,
        ActualPrice = 10000,
    };

    private static readonly BudgetItemViewModel MyDeletedIncome = MyPlannedIncome with
    {
        BudgetItemId = new BudgetItemIdentification(ProjectId, 4),
        Name = "Удалённый доход",
        State = BudgetItemStateView.Rejected,
    };

    private static readonly UserInfoHeader[] Masters =
    [
        new(Me, new UserDisplayName("Иван Мастеров", null), null),
        new(OtherMaster, new UserDisplayName("Марья Мастериха", null), null),
    ];

    private readonly FakeIncomesClient incomesClient = new([MyPlannedIncome, OthersPlannedIncome, MyReceivedIncome, MyDeletedIncome]);

    // По умолчанию — мастер без права на деньги
    private readonly CurrentProjectAccessState projectAccess = new() { Access = new(ProjectId, [Permission.None]) };

    public IncomesPageTest()
    {
        Services.AddSingleton<IIncomesClient>(incomesClient);
        Services.AddSingleton<IMasterClient>(new FakeMasterClient(Masters));
        Services.AddSingleton<IUriLocator<UserLinkViewModel>>(new FakeUserLinkLocator());
        Services.AddSingleton(new CurrentUserState { User = Masters[0] });
        Services.AddSingleton(projectAccess);
        _ = AddBunitPersistentComponentState();
        Services.AddScoped<SelectorListCache>();
        Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        JSInterop.Mode = JSRuntimeMode.Loose;
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
    }

    [Fact]
    public void WithoutMoneyRightsOnlyReceiveOwnPlannedIncome()
    {
        var cut = RenderPage();

        RowButtons(cut, "Мой спонсор").ShouldBe(["Получил"]);
        RowButtons(cut, "Чужой грант").ShouldBeEmpty();
        RowButtons(cut, "Полученный мерч").ShouldBeEmpty();
        RowButtons(cut, "Удалённый доход").ShouldBeEmpty();
    }

    [Fact]
    public void WithMoneyRightsReceiveEditDeleteButNothingOnDeleted()
    {
        GrantMoneyRights();
        var cut = RenderPage();

        RowButtons(cut, "Мой спонсор").ShouldBe(["Получил", "Изменить", "Удалить"]);
        RowButtons(cut, "Чужой грант").ShouldBe(["Получил", "Изменить", "Удалить"]);
        RowButtons(cut, "Полученный мерч").ShouldBe(["Изменить", "Удалить"]);
        RowButtons(cut, "Удалённый доход").ShouldBeEmpty();
    }

    [Fact]
    public void ShowsIncomeLabelsAndNoApproval()
    {
        GrantMoneyRights();
        var cut = RenderPage();

        cut.FindAll("button").ShouldContain(button => button.TextContent.Trim() == "Новый доход");
        cut.FindAll("a").Single(a => a.TextContent.Trim() == "Скачать Excel")
            .GetAttribute("href").ShouldBe("/webapi/1/incomes/export?export=xlsx");
        cut.FindAll("button").ShouldNotContain(button => button.TextContent.Trim() == "Одобрить" || button.TextContent.Trim() == "Отклонить");
        cut.FindAll("span.join-badge").Select(badge => badge.TextContent.Trim())
            .ShouldBe(["Запланирован", "Запланирован", "Получен", "Удалён"]);
    }

    [Fact]
    public async Task NewIncomeWithoutMoneyRightsIsOnCurrentUserWithoutMasterChoice()
    {
        var cut = RenderPage();

        ClickButton(cut, "Новый доход");

        cut.Find(".join-dialog__caption").TextContent.Trim().ShouldBe("Новый доход");
        cut.FindAll("dialog details.join-typed-selector").ShouldBeEmpty();

        var dialog = cut.Find("dialog");
        dialog.QuerySelectorAll("input[type=text]")[0].Change("Продажа мерча");
        dialog.QuerySelectorAll("input[type=text]")[1].Change("Мерч");
        dialog.QuerySelectorAll("input[type=number]")[0].Change("10");
        dialog.QuerySelectorAll("input[type=number]")[1].Change("500");
        await SubmitDialogAsync(cut, dialog);

        cut.WaitForAssertion(() =>
        {
            incomesClient.Created.ShouldNotBeNull();
            incomesClient.Created.MasterId.ShouldBe(Me);
            incomesClient.Created.Name.ShouldBe("Продажа мерча");
        });
    }

    [Fact]
    public void NewIncomeWithMoneyRightsAllowsChoosingMaster()
    {
        GrantMoneyRights();
        var cut = RenderPage();

        ClickButton(cut, "Новый доход");

        cut.Find("dialog details.join-typed-selector summary .join-typed-selector__value").TextContent.Trim().ShouldBe("Иван Мастеров");
    }

    [Fact]
    public async Task ReceiveRecordsFactPrefilledFromPlan()
    {
        var cut = RenderPage();

        cut.FindAll("tr").Single(row => row.TextContent.Contains("Мой спонсор"))
            .QuerySelectorAll("button").Single(button => button.TextContent.Trim() == "Получил").Click();

        var dialog = cut.FindAll("dialog").Single(d => d.TextContent.Contains("Получен доход «Мой спонсор»"));
        await SubmitDialogAsync(cut, dialog);

        cut.WaitForAssertion(() =>
            incomesClient.ActualSet.ShouldBe((MyPlannedIncome.BudgetItemId, new IncomeActualDto(1, 10000, new DateOnly(2026, 3, 1)))));
        incomesClient.Edited.ShouldBeNull();
    }

    [Fact]
    public async Task DeleteAsksConfirmationAndDeletes()
    {
        GrantMoneyRights();
        var cut = RenderPage();

        cut.FindAll("tr").Single(row => row.TextContent.Contains("Чужой грант"))
            .QuerySelectorAll("button").Single(button => button.Closest("dialog") is null && button.TextContent.Trim() == "Удалить").Click();

        var confirmDialog = cut.FindAll("dialog").Single(dialog => dialog.TextContent.Contains("Удалить доход «Чужой грант»?"));
        await confirmDialog.QuerySelectorAll(".join-dialog__footer button")[0].ClickAsync(new MouseEventArgs());
        await confirmDialog.TriggerEventAsync("onclose", EventArgs.Empty);

        cut.WaitForAssertion(() => incomesClient.Deleted.ShouldBe(OthersPlannedIncome.BudgetItemId));
    }

    [Fact]
    public async Task AfterDeleteNoButtonStaysInProgress()
    {
        // Удаляем доход из второй строки: он уезжает наверх, а на его место встаёт соседний доход
        // с такими же кнопками. Строки грида не привязаны к доходам — кнопка «Удалить» соседа
        // не должна унаследовать «Удаляем…» от удалённого.
        GrantMoneyRights();
        var cut = RenderPage();

        cut.FindAll("tr").Single(row => row.TextContent.Contains("Чужой грант"))
            .QuerySelectorAll("button").Single(button => button.Closest("dialog") is null && button.TextContent.Trim() == "Удалить").Click();
        var confirmDialog = cut.FindAll("dialog").Single(dialog => dialog.TextContent.Contains("Удалить доход «Чужой грант»?"));
        await confirmDialog.QuerySelectorAll(".join-dialog__footer button")[0].ClickAsync(new MouseEventArgs());
        await confirmDialog.TriggerEventAsync("onclose", EventArgs.Empty);

        cut.WaitForAssertion(() => cut.FindAll("span.join-badge")[0].TextContent.Trim().ShouldBe("Удалён"));
        // Кнопка снимает прогресс после завершения обработчика, следующим рендером после грида — ждём его
        cut.WaitForAssertion(() =>
        {
            ButtonsInProgress(cut).ShouldBeEmpty();
            RowButtons(cut, "Мой спонсор").ShouldBe(["Получил", "Изменить", "Удалить"]);
        });
    }

    [Fact]
    public async Task EditSendsEditIncome()
    {
        GrantMoneyRights();
        var cut = RenderPage();

        cut.FindAll("tr").Single(row => row.TextContent.Contains("Полученный мерч"))
            .QuerySelectorAll("button").Single(button => button.TextContent.Trim() == "Изменить").Click();

        cut.Find(".join-dialog__caption").TextContent.Trim().ShouldBe("Редактирование дохода");
        await SubmitDialogAsync(cut, cut.Find("dialog"));

        cut.WaitForAssertion(() =>
        {
            incomesClient.Edited.ShouldNotBeNull();
            incomesClient.Edited.Value.Id.ShouldBe(MyReceivedIncome.BudgetItemId);
            incomesClient.Edited.Value.Model.ActualPrice.ShouldBe(10000);
        });
    }

    [Fact]
    public async Task ServerRefusalShownOnPage()
    {
        incomesClient.ActualFailure = new ServerProblemException("Факт уже записан");
        var cut = RenderPage();

        cut.FindAll("tr").Single(row => row.TextContent.Contains("Мой спонсор"))
            .QuerySelectorAll("button").Single(button => button.TextContent.Trim() == "Получил").Click();
        var dialog = cut.FindAll("dialog").Single(d => d.TextContent.Contains("Получен доход «Мой спонсор»"));
        await SubmitDialogAsync(cut, dialog);

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Ошибка: Факт уже записан"));
    }

    [Fact]
    public void LoadRefusalShowsReasonInsteadOfPage()
    {
        incomesClient.LoadFailure = new ServerProblemException("Недостаточно прав для этого действия");

        var cut = RenderPage();

        cut.Find("[role=alert]").TextContent.ShouldContain("Не удалось загрузить: Недостаточно прав для этого действия");
        cut.FindAll("button").ShouldBeEmpty();
    }

    [Fact]
    public void MoneyRightsInOtherProjectDoNotCount()
    {
        projectAccess.Access = new(new ProjectIdentification(2), [Permission.None, Permission.CanManageMoney]);
        var cut = RenderPage();

        RowButtons(cut, "Мой спонсор").ShouldBe(["Получил"]);
        RowButtons(cut, "Чужой грант").ShouldBeEmpty();
    }

    [Fact]
    public async Task CreateQueryParamOpensDialogAutomaticallyAndThenCleansAddress()
    {
        // Кнопка «Новый доход» на сводке по деньгам ведёт на incomes?create=1
        Services.GetRequiredService<NavigationManager>().NavigateTo("http://localhost/1/money/incomes?create=1");
        var cut = RenderPage();

        // Диалог создания открылся без клика: дата предзаполнена последней датой дохода
        cut.WaitForAssertion(() => cut.Find("dialog input[name=OccurredAt]").GetAttribute("value").ShouldBe("2026-03-01"));
        cut.Find(".join-dialog__caption").TextContent.Trim().ShouldBe("Новый доход");

        var editDialog = cut.FindAll("dialog")[0];
        await editDialog.QuerySelectorAll(".join-dialog__footer button")[1].ClickAsync(new MouseEventArgs());
        await editDialog.TriggerEventAsync("onclose", EventArgs.Empty);

        JSInterop.VerifyInvoke("history.replaceState");
    }

    [Fact]
    public void WithoutCreateQueryParamDialogNotOpenedAndAddressUntouched()
    {
        var cut = RenderPage();

        cut.Find("dialog input[name=OccurredAt]").GetAttribute("value").ShouldBeNullOrEmpty();
        JSInterop.VerifyNotInvoke("history.replaceState");
    }

    private void GrantMoneyRights() => projectAccess.Access = new(ProjectId, [Permission.None, Permission.CanManageMoney]);

    private IRenderedComponent<IncomesPage> RenderPage() => Render<IncomesPage>(p => p.Add(x => x.ProjectId, ProjectId));

    private static string[] RowButtons(IRenderedComponent<IncomesPage> cut, string incomeName)
        => [.. cut.FindAll("tr").Single(row => row.TextContent.Contains(incomeName))
            .QuerySelectorAll("button")
            .Where(button => button.Closest("dialog") is null)
            .Select(button => button.TextContent.Trim())];

    /// <summary>Кнопки страницы (вне диалогов) в состоянии прогресса — с иконкой песочных часов.</summary>
    private static string[] ButtonsInProgress(IRenderedComponent<IncomesPage> cut)
        => [.. cut.FindAll("button")
            .Where(button => button.Closest("dialog") is null && button.QuerySelector("use[href$='#hourglass']") is not null)
            .Select(button => button.TextContent.Trim())];

    private static void ClickButton(IRenderedComponent<IncomesPage> cut, string label)
        => cut.FindAll("button").Single(button => button.TextContent.Trim() == label).Click();

    private static async Task SubmitDialogAsync(IRenderedComponent<IncomesPage> cut, AngleSharp.Dom.IElement dialog)
    {
        await dialog.QuerySelectorAll(".join-dialog__footer button")[0].ClickAsync(new MouseEventArgs());
        await dialog.TriggerEventAsync("onclose", EventArgs.Empty);
    }

    private sealed class FakeIncomesClient(BudgetItemViewModel[] incomes) : IIncomesClient
    {
        public BudgetItemEditViewModel? Created { get; private set; }

        public (BudgetItemIdentification Id, BudgetItemEditViewModel Model)? Edited { get; private set; }

        public (BudgetItemIdentification Id, IncomeActualDto Model)? ActualSet { get; private set; }

        /// <summary>Исключение, которое бросит <c>SetIncomeActual</c>; null — успешно.</summary>
        public ServerProblemException? ActualFailure { get; set; }

        public BudgetItemIdentification? Deleted { get; private set; }

        /// <summary>Исключение, которое бросит <c>GetIncomes</c>; null — загрузка успешна.</summary>
        public Exception? LoadFailure { get; set; }

        /// <summary>Доходы проекта в порядке грида — последние изменённые сверху, как отдаёт сервер.</summary>
        private BudgetItemViewModel[] Incomes { get; set; } = incomes;

        public Task<IReadOnlyList<BudgetItemViewModel>> GetIncomes(ProjectIdentification projectId)
            => LoadFailure is { } failure
                ? Task.FromException<IReadOnlyList<BudgetItemViewModel>>(failure)
                : Task.FromResult<IReadOnlyList<BudgetItemViewModel>>(Incomes);

        public Task<IReadOnlyList<BudgetItemViewModel>> GetMyIncomes(ProjectIdentification projectId, UserIdentification? masterId = null)
            => throw new NotSupportedException();

        public Task<IReadOnlyCollection<string>> GetCategoryPathSuggestions(ProjectIdentification projectId)
            => Task.FromResult<IReadOnlyCollection<string>>([]);

        public Task<BudgetItemIdentification> CreateIncome(ProjectIdentification projectId, BudgetItemEditViewModel model)
        {
            Created = model;
            return Task.FromResult(new BudgetItemIdentification(projectId, 99));
        }

        public Task EditIncome(BudgetItemIdentification incomeId, BudgetItemEditViewModel model)
        {
            Edited = (incomeId, model);
            return Task.CompletedTask;
        }

        public Task SetIncomeActual(BudgetItemIdentification incomeId, IncomeActualDto model)
        {
            if (ActualFailure is { } failure)
            {
                return Task.FromException(failure);
            }
            ActualSet = (incomeId, model);
            return Task.CompletedTask;
        }

        public Task DeleteIncome(BudgetItemIdentification incomeId)
        {
            Deleted = incomeId;
            // Удалённый доход остаётся в гриде зачёркнутым и, как только что изменённый, уезжает наверх
            var deleted = Incomes.Single(income => income.BudgetItemId == incomeId) with { State = BudgetItemStateView.Rejected };
            Incomes = [deleted, .. Incomes.Where(income => income.BudgetItemId != incomeId)];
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
