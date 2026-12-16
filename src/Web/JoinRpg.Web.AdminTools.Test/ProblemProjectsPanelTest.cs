using Bunit;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.WebComponents;
using JoinRpg.DomainTypes;
using JoinRpg.Web.ProjectCommon.Projects;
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

    public ProblemProjectsPanelTest()
    {
        Services.AddSingleton<IProjectAdminClient>(client);
        Services.AddSingleton<IProjectAdminUriLocator, FakeLocator>();
        Services.AddSingleton<IUriLocator<ProjectIdentification>, FakeLocator>();
        Services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));

        var joinDialogModule = JSInterop.SetupModule("/_content/JoinRpg.Common.WebComponents/component-interop.js");
        joinDialogModule.SetupVoid("showModal", _ => true);
        joinDialogModule.SetupVoid("closeModal", _ => true);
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

    [Fact]
    public void UnblockIsOfferedOnlyForBlocked()
    {
        var cut = Render<ProblemProjectsPanel>();

        cut.FindAll("tr").Single(r => r.TextContent.Contains(Blocked.ProjectName)).TextContent.ShouldContain("снять блокировку");
        cut.FindAll("tr").Single(r => r.TextContent.Contains(Stale.ProjectName)).TextContent.ShouldNotContain("снять блокировку");
    }

    /// <summary>Админ остаётся на странице: закрытый проект пропадает из списка без перезагрузки.</summary>
    [Fact]
    public async Task ConfirmedClose_ClosesProjectAndRemovesItFromList()
    {
        var cut = Render<ProblemProjectsPanel>();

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
        var cut = Render<ProblemProjectsPanel>();

        var closing = ClickClose(cut, Stale.ProjectName);
        await ClickDialogButton(cut, "Отменить");
        await closing;

        client.Closed.ShouldBeEmpty();
    }

    [Fact]
    public async Task ServerRefusal_IsShownAboveTable()
    {
        client.FailWith = new ServerProblemException("Проект находится в архиве");
        var cut = Render<ProblemProjectsPanel>();

        var closing = ClickClose(cut, Stale.ProjectName);
        await ClickDialogButton(cut, "Закрыть проект");
        await closing;

        // Диалог уже закрыт — ошибка показывается на самой странице, над таблицами
        cut.WaitForAssertion(() => cut.Find("h3").PreviousElementSibling!.TextContent.ShouldContain("Проект находится в архиве"));
        client.Closed.ShouldBeEmpty();
    }

    private class FakeLocator : IProjectAdminUriLocator, IUriLocator<ProjectIdentification>
    {
        public Uri GetUnblockUri(ProjectIdentification projectId) => new($"https://test/{projectId.Value}/unblock");
        public Uri GetUri(ProjectIdentification target) => new($"https://test/{target.Value}/home");
    }

    private class FakeProjectAdminClient(List<ProblemProjectViewModel> blocked, List<ProblemProjectViewModel> stale) : IProjectAdminClient
    {
        public List<ProjectIdentification> Closed { get; } = [];
        public Exception? FailWith { get; set; }

        public Task<ProblemProjectsViewModel> GetProblemProjects()
            => Task.FromResult(new ProblemProjectsViewModel(
                [.. blocked.Where(p => !Closed.Contains(p.ProjectId))],
                [.. stale.Where(p => !Closed.Contains(p.ProjectId))]));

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
