using Bunit;
using JoinRpg.Common.WebComponents;
using JoinRpg.IdPortal.Client.OAuth;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace JoinRpg.IdPortal.Test.Components;

/// <summary>Остров «Подключённые приложения»: диалог подтверждения, вызов отзыва, ошибки и подписи проектов.</summary>
public class ConnectedAppsPanelTest : BunitContext
{
    private readonly FakeConnectedAppsClient client = new();

    public ConnectedAppsPanelTest()
    {
        _ = Services.AddSingleton<IConnectedAppsClient>(client);

        var dialogModule = JSInterop.SetupModule("./_content/JoinRpg.Common.WebComponents/component-interop.js");
        _ = dialogModule.SetupVoid("showModal", _ => true);
        _ = dialogModule.SetupVoid("closeModal", _ => true);
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
    }

    [Fact]
    public async Task Confirmed_RevokesChosenAppAndRemovesRow()
    {
        client.Apps = [App("first", "Первый"), App("second", "Второй")];
        var cut = Render<ConnectedAppsPanel>();

        await RevokeAsync(cut, "Второй", "Да");

        client.Revoked.ShouldBe(["second"]);
        cut.WaitForAssertion(() => RowTexts(cut).ShouldHaveSingleItem().ShouldContain("Первый"));
    }

    [Fact]
    public async Task Declined_RevokesNothing()
    {
        client.Apps = [App("first", "Первый")];
        var cut = Render<ConnectedAppsPanel>();

        await RevokeAsync(cut, "Первый", "Нет");

        client.Revoked.ShouldBeEmpty();
        RowTexts(cut).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task RevokeFailed_KeepsRowAndShowsError()
    {
        client.Apps = [App("first", "Первый")];
        client.RevokeFailure = new InvalidOperationException("база недоступна");
        var cut = Render<ConnectedAppsPanel>();

        await RevokeAsync(cut, "Первый", "Да");

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Не удалось отозвать доступ «Первый»"));
        cut.Markup.ShouldNotContain("база недоступна");
        RowTexts(cut).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task RevokeRefused_ShowsServerReason()
    {
        client.Apps = [App("first", "Первый")];
        client.RevokeFailure = new ServerProblemException("Страница устарела");
        var cut = Render<ConnectedAppsPanel>();

        await RevokeAsync(cut, "Первый", "Да");

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Страница устарела"));
        RowTexts(cut).ShouldHaveSingleItem();
    }

    /// <summary>Необработанное исключение при загрузке оставило бы пользователя перед вечной «загрузкой».</summary>
    [Fact]
    public void LoadFailed_ShowsErrorInsteadOfEmptyList()
    {
        client.LoadFailure = new HttpRequestException("Internal Server Error");

        var cut = Render<ConnectedAppsPanel>();

        cut.Markup.ShouldContain("Не удалось загрузить");
        cut.Markup.ShouldNotContain("Internal Server Error");
        cut.Markup.ShouldNotContain("Вы не давали доступ ни одному приложению.");
    }

    /// <summary>Иначе данные грузились бы дважды: на сервере и в браузере.</summary>
    [Fact]
    public void Prerender_DoesNotLoadApps()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = Render<ConnectedAppsPanel>();

        client.LoadCount.ShouldBe(0);
        _ = cut.FindComponent<JoinLoadingMessage>();
    }

    [Fact]
    public void NoApps_ShowsEmptyText()
        => Render<ConnectedAppsPanel>().Markup.ShouldContain("Вы не давали доступ ни одному приложению.");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LongTermAccess_IsMentionedOnlyWhenGranted(bool isLongTerm)
    {
        client.Apps = [App("first", "Первый") with { IsLongTerm = isLongTerm }];

        RowTexts(Render<ConnectedAppsPanel>()).ShouldHaveSingleItem()
            .Contains("Доступ сохранится, пока вы его не отзовёте").ShouldBe(isLongTerm);
    }

    /// <summary>Проекты, к которым доступа уже нет, не должны молча пропадать из списка.</summary>
    [Fact]
    public void UnavailableProjects_AreExplained()
    {
        client.Apps =
        [
            App("first", "Первый",
                new(1, "Живой", ConnectedAppProjectState.Active),
                new(2, "Старый", ConnectedAppProjectState.Archived),
                new(3, "Чужой", ConnectedAppProjectState.NotMaster),
                new(4, null, ConnectedAppProjectState.Unavailable)),
        ];

        var items = Render<ConnectedAppsPanel>().FindAll(".join-item-list-panel__content li").Select(li => li.TextContent);

        items.TakeLast(4).ShouldBe(["Живой", "Старый (в архиве)", "Чужой (вы больше не мастер)", "Проект №4"]);
    }

    private static IEnumerable<string> RowTexts(IRenderedComponent<ConnectedAppsPanel> cut)
        => cut.FindAll(".join-item-list-panel__item").Select(row => row.TextContent);

    private static async Task RevokeAsync(IRenderedComponent<ConnectedAppsPanel> cut, string appName, string answer)
    {
        var click = cut.FindAll(".join-item-list-panel__item").Single(row => row.TextContent.Contains(appName))
            .QuerySelector("button")!.ClickAsync(new MouseEventArgs());

        cut.Find("dialog").TextContent.ShouldContain($"«{appName}»");
        await cut.FindAll("dialog button").Single(b => b.TextContent.Trim() == answer).ClickAsync(new MouseEventArgs());
        // В браузере событие close шлёт сам <dialog>.
        await cut.Find("dialog").TriggerEventAsync("onclose", EventArgs.Empty);
        await click;
    }

    private static ConnectedAppViewModel App(string id, string name, params ConnectedAppProjectViewModel[] projects)
        => new(id, name, CimdHost: null, new OAuthScopeSet { JoinRpgRead = true }, IsLongTerm: true, projects, GrantedAt: null);

    private sealed class FakeConnectedAppsClient : IConnectedAppsClient
    {
        public IReadOnlyList<ConnectedAppViewModel> Apps { get; set; } = [];
        public Exception? LoadFailure { get; set; }
        public Exception? RevokeFailure { get; set; }
        public int LoadCount { get; private set; }
        public List<string> Revoked { get; } = [];

        public Task<IReadOnlyList<ConnectedAppViewModel>> GetAppsAsync()
        {
            LoadCount++;
            return LoadFailure is null
                ? Task.FromResult(Apps)
                : Task.FromException<IReadOnlyList<ConnectedAppViewModel>>(LoadFailure);
        }

        public Task RevokeAsync(string applicationId)
        {
            if (RevokeFailure is not null)
            {
                return Task.FromException(RevokeFailure);
            }
            Revoked.Add(applicationId);
            return Task.CompletedTask;
        }
    }
}
