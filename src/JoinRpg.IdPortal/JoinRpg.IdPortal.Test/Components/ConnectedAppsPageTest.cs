using System.Reflection;
using System.Security.Claims;
using Bunit;
using JoinRpg.Data.Interfaces;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.IdPortal.Components.Pages;
using JoinRpg.IdPortal.OAuthServer;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace JoinRpg.IdPortal.Test.Components;

/// <summary>Страница «Подключённые приложения»: диалог подтверждения, вызов отзыва и подписи проектов.</summary>
public class ConnectedAppsPageTest : BunitContext
{
    private static readonly UserIdentification CurrentUser = new(42);
    private readonly FakeConnectedAppsService service = new();
    private readonly FakeProjects projects;

    public ConnectedAppsPageTest()
    {
        var repository = DispatchProxy.Create<IProjectRepository, FakeProjects>();
        projects = (FakeProjects)(object)repository;
        _ = Services.AddSingleton(repository);
        _ = Services.AddSingleton<IConnectedAppsService>(service);
        _ = AddAuthorization().SetAuthorized("user").SetClaims(
            new Claim(ClaimTypes.NameIdentifier, CurrentUser.Value.ToString()));

        var dialogModule = JSInterop.SetupModule("./_content/JoinRpg.Common.WebComponents/component-interop.js");
        _ = dialogModule.SetupVoid("showModal", _ => true);
        _ = dialogModule.SetupVoid("closeModal", _ => true);
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));
    }

    [Fact]
    public async Task Confirmed_RevokesChosenAppOfCurrentUserAndRemovesRow()
    {
        service.Apps = [App("first", "Первый"), App("second", "Второй")];
        var cut = Render<ConnectedAppsPage>();

        await RevokeAsync(cut, "Второй", "Да");

        service.LoadedFor.ShouldBe(CurrentUser);
        service.Revoked.ShouldBe([(CurrentUser, "second")]);
        cut.WaitForAssertion(() => RowTexts(cut).ShouldHaveSingleItem().ShouldContain("Первый"));
    }

    [Fact]
    public async Task Declined_RevokesNothing()
    {
        service.Apps = [App("first", "Первый")];
        var cut = Render<ConnectedAppsPage>();

        await RevokeAsync(cut, "Первый", "Нет");

        service.Revoked.ShouldBeEmpty();
        RowTexts(cut).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task RevokeFailed_KeepsRowAndShowsError()
    {
        service.Apps = [App("first", "Первый")];
        service.Failure = new InvalidOperationException("база недоступна");
        var cut = Render<ConnectedAppsPage>();

        await RevokeAsync(cut, "Первый", "Да");

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Не удалось отозвать доступ «Первый»"));
        cut.Markup.ShouldNotContain("база недоступна");
        RowTexts(cut).ShouldHaveSingleItem();
    }

    [Fact]
    public void NoApps_ShowsEmptyText()
        => Render<ConnectedAppsPage>().Markup.ShouldContain("Вы не давали доступ ни одному приложению.");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LongTermAccess_IsMentionedOnlyWhenGranted(bool isLongTerm)
    {
        service.Apps = [App("first", "Первый") with { IsLongTerm = isLongTerm }];

        RowTexts(Render<ConnectedAppsPage>()).ShouldHaveSingleItem()
            .Contains("Доступ сохранится, пока вы его не отзовёте").ShouldBe(isLongTerm);
    }

    /// <summary>Проекты, к которым доступа уже нет, не должны молча пропадать из списка.</summary>
    [Fact]
    public void UnavailableProjects_AreExplained()
    {
        service.Apps = [App("first", "Первый", 1, 2, 3, 4)];
        projects.Items =
        [
            Project(1, "Живой", ProjectLifecycleStatus.ActiveClaimsOpen, isMaster: true),
            Project(2, "Старый", ProjectLifecycleStatus.Archived, isMaster: true),
            Project(3, "Чужой", ProjectLifecycleStatus.ActiveClaimsOpen, isMaster: false),
        ];

        var items = Render<ConnectedAppsPage>().FindAll(".join-item-list-panel__content li").Select(li => li.TextContent);

        items.TakeLast(4).ShouldBe(["Живой", "Старый (в архиве)", "Чужой (вы больше не мастер)", "Проект №4"]);
    }

    private static IEnumerable<string> RowTexts(IRenderedComponent<ConnectedAppsPage> cut)
        => cut.FindAll(".join-item-list-panel__item").Select(row => row.TextContent);

    private static async Task RevokeAsync(IRenderedComponent<ConnectedAppsPage> cut, string appName, string answer)
    {
        var click = cut.FindAll(".join-item-list-panel__item").Single(row => row.TextContent.Contains(appName))
            .QuerySelector("button")!.ClickAsync(new MouseEventArgs());

        cut.Find("dialog").TextContent.ShouldContain($"«{appName}»");
        await cut.FindAll("dialog button").Single(b => b.TextContent.Trim() == answer).ClickAsync(new MouseEventArgs());
        // В браузере событие close шлёт сам <dialog>.
        await cut.Find("dialog").TriggerEventAsync("onclose", EventArgs.Empty);
        await click;
    }

    private static ConnectedApp App(string id, string name, params int[] projectIds)
        => new(id, name, CimdHost: null, [JoinRpgScopes.Read], IsLongTerm: true, [.. projectIds.Select(p => new ProjectIdentification(p))], GrantedAt: null);

    private static ProjectPersonalizedInfo Project(int id, string name, ProjectLifecycleStatus status, bool isMaster)
        => new(new ProjectIdentification(id), status, PublishPlot: false, new ProjectName(name), ActiveClaimsCount: 0,
            HasMyClaims: false, HasMyMasterAccess: isMaster, LastKogdaIgraId: null, IsPublicProject: true);

    private sealed class FakeConnectedAppsService : IConnectedAppsService
    {
        public IReadOnlyList<ConnectedApp> Apps { get; set; } = [];
        public Exception? Failure { get; set; }
        public UserIdentification? LoadedFor { get; private set; }
        public List<(UserIdentification User, string ApplicationId)> Revoked { get; } = [];

        public Task<IReadOnlyList<ConnectedApp>> GetConnectedAppsAsync(UserIdentification user, CancellationToken ct = default)
        {
            LoadedFor = user;
            return Task.FromResult(Apps);
        }

        public Task RevokeAsync(UserIdentification user, string applicationId, CancellationToken ct = default)
        {
            if (Failure is not null)
            {
                return Task.FromException(Failure);
            }
            Revoked.Add((user, applicationId));
            return Task.CompletedTask;
        }
    }

    /// <summary>Из большого репозитория странице нужен один метод — остальные вызывать нельзя.</summary>
    public class FakeProjects : DispatchProxy
    {
        public ProjectPersonalizedInfo[] Items { get; set; } = [];

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
            => targetMethod?.Name switch
            {
                nameof(IProjectRepository.GetProjectsByIds) => Task.FromResult(Items),
                nameof(IDisposable.Dispose) => null,
                _ => throw new NotSupportedException(targetMethod?.Name),
            };
    }
}
