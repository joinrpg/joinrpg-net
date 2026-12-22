using Bunit;
using Bunit.TestDoubles;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.WebComponents;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Web.ProjectCommon.Projects;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Xunit;

namespace JoinRpg.Web.AdminTools.Test;

public class ProblemProjectsPanelTest : BunitContext
{
    private static readonly ProblemProjectViewModel Blocked =
        new(new ProjectIdentification(1), "Заблокированная игра", new DateTime(2026, 1, 1), new DateOnly(2026, 5, 1));

    private static readonly ProblemProjectViewModel Stale =
        new(new ProjectIdentification(2), "Брошенная игра", new DateTime(2025, 1, 1), null);

    private readonly FakeProjectAdminClient client = new([Blocked], [Stale]);
    private readonly BunitPersistentComponentState state;

    public ProblemProjectsPanelTest()
    {
        Services.AddSingleton<IProjectAdminClient>(client);
        Services.AddSingleton<IProjectUriLocator, FakeLocator>();
        Services.AddSingleton<IUriLocator<ProjectIdentification>, FakeLocator>();
        Services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        state = AddBunitPersistentComponentState();

        var joinDialogModule = JSInterop.SetupModule("./_content/JoinRpg.Common.WebComponents/component-interop.js");
        joinDialogModule.SetupVoid("showModal", _ => true);
        joinDialogModule.SetupVoid("closeModal", _ => true);
    }

    /// <summary>Панель с кнопками, которым нужен интерактивный рендер; RendererInfo — после регистрации сервисов теста.</summary>
    private IRenderedComponent<ProblemProjectsPanel> RenderPanel()
    {
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        return Render<ProblemProjectsPanel>();
    }

    private static Task ClickClose(IRenderedComponent<ProblemProjectsPanel> cut, string projectName)
        => cut.FindAll("tr").Single(r => r.TextContent.Contains(projectName))
            .QuerySelector("button")!.ClickAsync(new MouseEventArgs());

    /// <summary>Закрытие нативного dialog в bUnit не случается само: событие close шлём вручную.</summary>
    private static async Task ClickDialogButton(IRenderedComponent<ProblemProjectsPanel> cut, string label)
    {
        await cut.FindAll("dialog button").Single(b => b.TextContent.Contains(label)).ClickAsync(new MouseEventArgs());
        await cut.Find("dialog").TriggerEventAsync("onclose", EventArgs.Empty);
    }

    /// <summary>Остров пререндерится: список, загруженный на сервере, WebAssembly берёт из состояния страницы, а не грузит снова.</summary>
    [Fact]
    public void PrerenderedListIsRestoredWithoutSecondLoad()
    {
        _ = RenderPanel();
        state.TriggerOnPersisting();

        var cut = RenderPanel();

        client.LoadCount.ShouldBe(1);
        cut.FindAll("tr").ShouldContain(r => r.TextContent.Contains(Stale.ProjectName));
        // Ссылка строится из восстановленного ProjectId — проверяем, что он пережил сериализацию
        cut.Find("a[href='https://test/1/unblock']").ShouldNotBeNull();
    }

    [Fact]
    public void UnblockIsOfferedOnlyForBlocked()
    {
        var cut = RenderPanel();

        cut.FindAll("tr").Single(r => r.TextContent.Contains(Blocked.ProjectName)).TextContent.ShouldContain("снять блокировку");
        cut.FindAll("tr").Single(r => r.TextContent.Contains(Stale.ProjectName)).TextContent.ShouldNotContain("снять блокировку");
    }

    /// <summary>Админ остаётся на странице: закрытый проект пропадает из списка без перезагрузки.</summary>
    [Fact]
    public async Task ConfirmedClose_ClosesProjectAndRemovesItFromList()
    {
        var cut = RenderPanel();

        var closing = ClickClose(cut, Stale.ProjectName);
        cut.Find("dialog").TextContent.ShouldContain(Stale.ProjectName);
        await ClickDialogButton(cut, "Закрыть проект");
        await closing;

        client.Closed.ShouldBe([Stale.ProjectId]);
        cut.WaitForAssertion(() => cut.FindAll("tr").ShouldNotContain(r => r.TextContent.Contains(Stale.ProjectName)));
    }

    [Fact]
    public async Task CancelledClose_DoesNotCloseProject()
    {
        var cut = RenderPanel();

        var closing = ClickClose(cut, Stale.ProjectName);
        await ClickDialogButton(cut, "Отменить");
        await closing;

        client.Closed.ShouldBeEmpty();
    }

    /// <summary>Кнопка не должна застревать в прогрессе: после отмены тот же проект можно закрыть сразу.</summary>
    [Fact]
    public async Task AfterCancel_SameProjectCanBeClosed()
    {
        var cut = RenderPanel();

        var cancelling = ClickClose(cut, Stale.ProjectName);
        await ClickDialogButton(cut, "Отменить");
        await cancelling;

        var closing = ClickClose(cut, Stale.ProjectName);
        await ClickDialogButton(cut, "Закрыть проект");
        await closing;

        client.Closed.ShouldBe([Stale.ProjectId]);
    }

    /// <summary>
    /// Строки таблицы переиспользуются по позиции: кнопка следующего проекта, вставшая на место закрытого,
    /// тоже должна работать.
    /// </summary>
    [Fact]
    public async Task AfterClose_NextProjectInSamePositionCanBeClosed()
    {
        var next = Stale with { ProjectId = new ProjectIdentification(3), ProjectName = "Ещё одна брошенная игра" };
        var twoStale = new FakeProjectAdminClient([], [Stale, next]);
        Services.AddSingleton<IProjectAdminClient>(twoStale);
        var cut = RenderPanel();

        var first = ClickClose(cut, Stale.ProjectName);
        await ClickDialogButton(cut, "Закрыть проект");
        await first;
        cut.WaitForAssertion(() => cut.FindAll("tr").ShouldNotContain(r => r.TextContent.Contains(Stale.ProjectName)));

        var second = ClickClose(cut, next.ProjectName);
        await ClickDialogButton(cut, "Закрыть проект");
        await second;

        twoStale.Closed.ShouldBe([Stale.ProjectId, next.ProjectId]);
    }

    [Fact]
    public async Task ReloadFailureAfterClose_IsShown()
    {
        var cut = RenderPanel();
        client.FailReload = true;

        var closing = ClickClose(cut, Stale.ProjectName);
        await ClickDialogButton(cut, "Закрыть проект");
        await closing;

        cut.WaitForAssertion(() => cut.Find("h3").PreviousElementSibling!.TextContent.ShouldContain("список не обновился"));
    }

    [Fact]
    public async Task ServerRefusal_IsShownAboveTable()
    {
        client.FailWith = new ServerProblemException("Проект находится в архиве");
        var cut = RenderPanel();

        var closing = ClickClose(cut, Stale.ProjectName);
        await ClickDialogButton(cut, "Закрыть проект");
        await closing;

        // Диалог уже закрыт — ошибка показывается на самой странице, над таблицами
        cut.WaitForAssertion(() => cut.Find("h3").PreviousElementSibling!.TextContent.ShouldContain("Проект находится в архиве"));
        client.Closed.ShouldBeEmpty();
    }

    private class FakeLocator : IProjectUriLocator, IUriLocator<ProjectIdentification>
    {
        public Uri GetUnblockUri(ProjectIdentification projectId) => new($"https://test/{projectId.Value}/unblock");
        public Uri GetUri(ProjectIdentification target) => new($"https://test/{target.Value}/home");

        public Uri GetMyClaimUri(ProjectIdentification projectId) => throw new NotSupportedException();
        public Uri GetAddClaimUri(ProjectIdentification projectId) => throw new NotSupportedException();
        public Uri GetCreatePlotUri(ProjectIdentification projectId) => throw new NotSupportedException();
        public Uri GetRolesListUri(ProjectIdentification projectId) => throw new NotSupportedException();
        public Uri GetCaptainCabinetUri(ProjectIdentification projectId) => throw new NotSupportedException();
        public Uri GetCreateCharacterUri(ProjectIdentification projectId) => throw new NotSupportedException();
        public Uri GetMassMailUri(ProjectIdentification projectId, IReadOnlyCollection<ClaimIdentification> claimIds) => throw new NotSupportedException();
        public Uri GetPrintCharactersUri(ProjectIdentification projectId, IReadOnlyCollection<CharacterIdentification> characterIds) => throw new NotSupportedException();
        public Uri GetPrintBadgesUri(ProjectIdentification projectId, IReadOnlyCollection<CharacterIdentification> characterIds) => throw new NotSupportedException();
        public Uri GetPrintHandoutUri(ProjectIdentification projectId, IReadOnlyCollection<CharacterIdentification> characterIds) => throw new NotSupportedException();
        public Uri GetPrintStickersUri(ProjectIdentification projectId, IReadOnlyCollection<CharacterIdentification> characterIds) => throw new NotSupportedException();
        public Uri GetRoleGridEditUri(ProjectRolesListIdentification rolesListId) => throw new NotSupportedException();
        public Uri GetRoleGridPrintUri(ProjectRolesListIdentification rolesListId) => throw new NotSupportedException();
        public Uri GetClassicRoleGridPrintUri(ProjectIdentification projectId, CharacterGroupIdentification? groupId, bool hotOnly) => throw new NotSupportedException();
    }

    private class FakeProjectAdminClient(List<ProblemProjectViewModel> blocked, List<ProblemProjectViewModel> stale) : IProjectAdminClient
    {
        public List<ProjectIdentification> Closed { get; } = [];
        public Exception? FailWith { get; set; }
        public bool FailReload { get; set; }
        public int LoadCount { get; private set; }

        public Task<ProblemProjectsViewModel> GetProblemProjects()
        {
            LoadCount++;
            return FailReload
                ? throw new HttpRequestException("Сеть недоступна")
                : Task.FromResult(new ProblemProjectsViewModel(
                    [.. blocked.Where(p => !Closed.Contains(p.ProjectId))],
                    [.. stale.Where(p => !Closed.Contains(p.ProjectId))]));
        }

        public Task CloseProject(ProjectIdentification projectId)
        {
            if (FailWith is not null)
            {
                throw FailWith;
            }
            Closed.Add(projectId);
            return Task.CompletedTask;
        }
    }
}
