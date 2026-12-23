using Bunit;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.PrimitiveTypes.Users;
using JoinRpg.Common.WebComponents;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.DomainTypes.ProjectMetadata.Payments;
using JoinRpg.Web.ProjectCommon;
using JoinRpg.Web.ProjectMasterTools.Finance;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Xunit;

namespace JoinRpg.Web.ProjectMasterTools.Test.Finance;

/// <summary>
/// Панель «Методы оплаты»: включение и выключение через API без перезагрузки страницы,
/// «Включить» у ещё не созданного метода создаёт его, отказ сервера показывается мастеру.
/// </summary>
public class FinancePaymentTypesPanelTest : BunitContext
{
    private static readonly ProjectIdentification ProjectId = new(1);
    private static readonly UserLinkViewModel Master = new(new UserIdentification(2), "Мастер", ViewMode.Show);
    private static readonly UserLinkViewModel PaymentsUser = new(new UserIdentification(9000), "Платёжная система", ViewMode.Show);

    private readonly FakeFinanceSettingsClient client = new();

    public FinancePaymentTypesPanelTest()
    {
        Services.AddSingleton<IFinanceSettingsClient>(client);
        Services.AddSingleton<IFinanceSettingsUriLocator>(new FakeUriLocator());
        Services.AddSingleton<IMasterClient>(new FakeMasterClient());
        Services.AddSingleton<IUriLocator<UserLinkViewModel>>(new FakeUserLinkLocator());
        _ = AddBunitPersistentComponentState();
        Services.AddScoped<SelectorListCache>();
        Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        JSInterop.Mode = JSRuntimeMode.Loose;
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
    }

    private static FinancePaymentTypeItemViewModel Online(bool isActive = false, bool canToggle = false)
        => new(isActive ? new PaymentTypeIdentification(ProjectId, 50) : null, PaymentTypeKind.Online, "Онлайн", isActive, false, PaymentsUser, canToggle);

    private static FinancePaymentTypeItemViewModel PotentialCash()
        => new(null, PaymentTypeKind.Cash, "Наличными", false, false, Master, CanToggle: true);

    private static FinancePaymentTypeItemViewModel Custom(int id, bool isActive = true)
        => new(new PaymentTypeIdentification(ProjectId, id), PaymentTypeKind.Custom, "Карта", isActive, false, Master, CanToggle: true);

    [Fact]
    public void OnlinePaymentTypeCannotBeEdited()
    {
        // Онлайн-оплату настраивает платёжная система — кнопки «Изменить» у неё нет
        client.PaymentTypes.Add(Online(isActive: true));
        var cut = RenderPanel();

        RowButtons(cut).ShouldNotContain("Изменить");
    }

    [Fact]
    public async Task EnablingPotentialCashCreatesItForThatMaster()
    {
        client.PaymentTypes.Add(PotentialCash());
        var cut = RenderPanel();

        await ClickAndConfirm(cut, "Включить", "Включить метод оплаты «Наличными»?");

        var created = client.CreatedPaymentType.ShouldNotBeNull();
        created.Kind.ShouldBe(PaymentTypeKind.Cash);
        created.MasterId.ShouldBe(Master.UserId);
        created.Name.ShouldBeNull();
        cut.WaitForAssertion(() => RowButtons(cut).ShouldContain("Выключить"));
    }

    [Fact]
    public async Task AdminEnablingOnlinePaymentCreatesItWithoutMaster()
    {
        client.PaymentTypes.Add(Online(canToggle: true));
        var cut = RenderPanel();

        await ClickAndConfirm(cut, "Включить", "Включить метод оплаты «Онлайн»?");

        var created = client.CreatedPaymentType.ShouldNotBeNull();
        created.Kind.ShouldBe(PaymentTypeKind.Online);
        // Онлайн-оплата не привязана к мастеру — сервис сам подставит служебного пользователя
        created.MasterId.ShouldBeNull();
    }

    [Fact]
    public async Task DisablingExistingTypeTogglesIt()
    {
        client.PaymentTypes.Add(Custom(7));
        var cut = RenderPanel();

        await ClickAndConfirm(cut, "Выключить", "Выключить метод оплаты «Карта»?");

        client.ToggledPaymentType.ShouldBe(new PaymentTypeIdentification(ProjectId, 7));
        cut.WaitForAssertion(() => RowButtons(cut).ShouldContain("Включить"));
    }

    [Fact]
    public async Task RefusalIsShown()
    {
        client.PaymentTypes.Add(Custom(7));
        client.SaveError = "Метод оплаты не найден. Обновите страницу и попробуйте ещё раз.";
        var cut = RenderPanel();

        await ClickAndConfirm(cut, "Выключить", "Выключить метод оплаты «Карта»?");

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Метод оплаты не найден"));
        RowButtons(cut).ShouldContain("Выключить");
    }

    [Fact]
    public async Task EditDialogSavesLinkAndDescription()
    {
        client.PaymentTypes.Add(Custom(7));
        var cut = RenderPanel();

        // Клик не awaited: обработчик ждёт закрытия диалога, заполнение — до завершения (как ClickAndConfirm)
        var click = RowActions(cut).Single(b => b.TextContent.Trim() == "Изменить").ClickAsync(new MouseEventArgs());
        var dialog = cut.FindAll("dialog").Single(d => d.TextContent.Contains("Изменение метода оплаты"));
        await dialog.QuerySelectorAll("input").Single(i => i.GetAttribute("name") == "EditPaymentType.PaymentLink")
            .TriggerEventAsync("oninput", new ChangeEventArgs { Value = "https://pay.example.com/1" });
        var description = dialog.QuerySelector("textarea").ShouldNotBeNull();
        await description.ChangeAsync(new ChangeEventArgs { Value = "Перевод на карту банка" });
        await dialog.QuerySelectorAll(".join-dialog__footer button")[0].ClickAsync(new MouseEventArgs());
        await dialog.TriggerEventAsync("onclose", EventArgs.Empty);
        await click;

        var edited = client.EditedPaymentType.ShouldNotBeNull();
        edited.Id.ShouldBe(new PaymentTypeIdentification(ProjectId, 7));
        edited.Model.Name.ShouldBe("Карта");
        edited.Model.PaymentLink.ShouldBe("https://pay.example.com/1");
        edited.Model.Description.ShouldBe("Перевод на карту банка");
    }

    [Fact]
    public async Task AddDialogSavesLinkAndDescription()
    {
        var cut = RenderPanel();

        // Клик не awaited: обработчик ждёт закрытия диалога, заполнение — до завершения (как ClickAndConfirm)
        var click = cut.FindAll("button").Single(b => b.TextContent.Contains("Добавить метод оплаты")).ClickAsync(new MouseEventArgs());
        // Диалог ищем заново на каждом шаге: ввод перерисовывает форму, старые обработчики устаревают
        AngleSharp.Dom.IElement Dialog() => cut.FindAll("dialog").Single(d => d.TextContent.Contains("Добавление безналичного метода оплаты"));
        await Input(Dialog(), "AddPaymentType.Name").TriggerEventAsync("oninput", new ChangeEventArgs { Value = "Карта" });
        await Dialog().QuerySelectorAll(".join-typed-selector__list input")[0].ChangeAsync(new ChangeEventArgs { Value = true });
        await Input(Dialog(), "AddPaymentType.PaymentLink").TriggerEventAsync("oninput", new ChangeEventArgs { Value = "https://pay.example.com/?order={claimId}" });
        await Dialog().QuerySelector("textarea").ShouldNotBeNull().ChangeAsync(new ChangeEventArgs { Value = "Перевод на карту банка" });
        await Dialog().QuerySelectorAll(".join-dialog__footer button")[0].ClickAsync(new MouseEventArgs());
        await Dialog().TriggerEventAsync("onclose", EventArgs.Empty);
        await click;

        var created = client.CreatedPaymentType.ShouldNotBeNull();
        created.Kind.ShouldBe(PaymentTypeKind.Custom);
        created.MasterId.ShouldBe(Master.UserId);
        created.Name.ShouldBe("Карта");
        created.PaymentLink.ShouldBe("https://pay.example.com/?order={claimId}");
        created.Description.ShouldBe("Перевод на карту банка");
    }

    private static AngleSharp.Dom.IElement Input(AngleSharp.Dom.IElement dialog, string name)
        => dialog.QuerySelectorAll("input").Single(i => i.GetAttribute("name") == name);

    [Fact]
    public async Task EditDialogOfNonCustomTypeHasOnlyLinkAndDescription()
    {
        client.PaymentTypes.Add(new FinancePaymentTypeItemViewModel(
            new PaymentTypeIdentification(ProjectId, 8), PaymentTypeKind.Cash, "Наличными", true, false, Master, CanToggle: true));
        var cut = RenderPanel();

        var click = RowActions(cut).Single(b => b.TextContent.Trim() == "Изменить").ClickAsync(new MouseEventArgs());

        // Название и «по умолчанию» — только у произвольного метода, у остальных они не редактируются
        var dialog = cut.FindAll("dialog").Single(d => d.TextContent.Contains("Изменение метода оплаты"));
        dialog.QuerySelectorAll("input").Select(i => i.GetAttribute("name")).ShouldNotContain("EditPaymentType.Name");
        dialog.QuerySelectorAll("input").Select(i => i.GetAttribute("name")).ShouldNotContain("EditPaymentType.IsDefault");
        dialog.QuerySelectorAll("input").Select(i => i.GetAttribute("name")).ShouldContain("EditPaymentType.PaymentLink");

        // Диалог закрываем: кнопка «Отмена», затем onclose — обработчик клика завершается
        await dialog.QuerySelectorAll(".join-dialog__footer button").Last(b => b.TextContent.Contains("Отмен")).ClickAsync(new MouseEventArgs());
        await dialog.TriggerEventAsync("onclose", EventArgs.Empty);
        await click;
        client.EditedPaymentType.ShouldBeNull();
    }

    [Fact]
    public void FeeWithoutActivePaymentTypesWarnsEvenInCollapsedHeader()
    {
        client.HasFeeSettings = true;
        client.PaymentTypes.Add(PotentialCash());
        var cut = RenderPanel();

        cut.Find(".join-collapse-panel__heading").TextContent.ShouldContain("Нет методов оплаты");
    }

    [Fact]
    public void WithoutFeeNoWarning()
    {
        client.PaymentTypes.Add(PotentialCash());
        var cut = RenderPanel();

        cut.Find(".join-collapse-panel__heading").TextContent.ShouldNotContain("Нет методов оплаты");
    }

    [Fact]
    public void WithoutMoneyPermissionNothingCanBeChanged()
    {
        client.HasEditAccess = false;
        client.PaymentTypes.Add(Custom(7));
        client.PaymentTypes.Add(PotentialCash());
        var cut = RenderPanel();

        cut.FindAll("button").ShouldNotContain(b => b.TextContent.Contains("Добавить метод оплаты"));
        RowButtons(cut).ShouldBeEmpty();
    }

    [Fact]
    public void ArchivedProjectShowsListReadOnly()
    {
        client.ProjectStatus = ProjectLifecycleStatus.Archived;
        client.PaymentTypes.Add(Custom(7));
        var cut = RenderPanel();

        cut.Find("table").TextContent.ShouldContain("Карта");
        RowButtons(cut).ShouldBeEmpty();
    }

    private IRenderedComponent<FinancePaymentTypesPanel> RenderPanel()
        => Render<FinancePaymentTypesPanel>(p => p.Add(x => x.ProjectId, ProjectId));

    /// <summary>Действия в строках таблицы: кнопки и ссылки-кнопки, без диалогов подтверждения и ссылок на профили мастеров.</summary>
    private static string[] RowButtons(IRenderedComponent<FinancePaymentTypesPanel> cut)
        => [.. RowActions(cut).Select(b => b.TextContent.Trim()).Where(t => t.Length > 0)];

    private static IEnumerable<AngleSharp.Dom.IElement> RowActions(IRenderedComponent<FinancePaymentTypesPanel> cut)
        => cut.FindAll("table button, table a")
            .Where(e => e.Closest("dialog") is null && e.GetAttribute("href")?.StartsWith("/user/") != true);

    private static async Task ClickAndConfirm(IRenderedComponent<FinancePaymentTypesPanel> cut, string buttonText, string question)
    {
        var click = RowActions(cut).Single(b => b.TextContent.Trim() == buttonText).ClickAsync(new MouseEventArgs());
        var confirm = cut.FindAll("dialog").Single(d => d.TextContent.Contains(question));
        await confirm.QuerySelectorAll("button").Single(b => b.TextContent.Trim() == buttonText).ClickAsync(new MouseEventArgs());
        await cut.FindAll("dialog").Single(d => d.TextContent.Contains(question)).TriggerEventAsync("onclose", EventArgs.Empty);
        await click;
    }

    private sealed class FakeUriLocator : IFinanceSettingsUriLocator
    {
        public Uri GetMasterSummaryExportUri(ProjectIdentification projectId, string token) => throw new NotSupportedException();
    }

    private sealed class FakeUserLinkLocator : IUriLocator<UserLinkViewModel>
    {
        public Uri GetUri(UserLinkViewModel target) => new($"/user/{target.UserId!.Value}", UriKind.Relative);
    }

    private sealed class FakeMasterClient : IMasterClient
    {
        public Task<List<UserInfoHeader>> GetMasters(int projectId)
            => Task.FromResult(new List<UserInfoHeader> { new(Master.UserId!, new UserDisplayName("Мастер", null), null) });
    }
}
