using Bunit;
using Bunit.TestDoubles;
using JoinRpg.Common.WebComponents;
using JoinRpg.DomainTypes;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Xunit;

namespace JoinRpg.Web.AdminTools.Test;

public class CloseProjectButtonTest : BunitContext
{
    private static readonly ProjectIdentification ProjectId = new(123);

    private readonly FakeProjectAdminClient client = new();

    public CloseProjectButtonTest()
    {
        Services.AddSingleton<IProjectAdminClient>(client);
        Services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));

        var joinDialogModule = JSInterop.SetupModule("/_content/JoinRpg.Common.WebComponents/component-interop.js");
        joinDialogModule.SetupVoid("showModal", _ => true);
        joinDialogModule.SetupVoid("closeModal", _ => true);
    }

    private IRenderedComponent<CloseProjectButton> RenderAndOpen()
    {
        var cut = Render<CloseProjectButton>(parameters => parameters
            .Add(c => c.ProjectId, ProjectId)
            .Add(c => c.ProjectName, "Брошенная игра"));
        cut.FindAll("button").First(b => b.TextContent.Contains("Закрыть…")).Click();
        return cut;
    }

    /// <summary>Кнопка подтверждения — последняя в футере.</summary>
    private static Task Confirm(IRenderedComponent<CloseProjectButton> cut)
        => cut.Find("dialog .join-dialog-footer").QuerySelectorAll("button").Last().ClickAsync(new MouseEventArgs());

    private BunitNavigationManager Navigation => Services.GetRequiredService<BunitNavigationManager>();

    /// <summary>Админ остаётся на странице проблемных проектов: перезагружаем её, а не уходим на проект.</summary>
    [Fact]
    public async Task Confirm_ClosesProjectAndReloadsPage()
    {
        var cut = RenderAndOpen();

        await Confirm(cut);

        client.Closed.ShouldBe([ProjectId]);
        Navigation.History.ShouldHaveSingleItem().Options.ForceLoad.ShouldBeTrue();
    }

    [Fact]
    public async Task ServerRefusal_IsShownInDialog_WithoutReload()
    {
        client.FailWith = new ServerProblemException("Проект находится в архиве");
        var cut = RenderAndOpen();

        await Confirm(cut);

        cut.WaitForAssertion(() => cut.Find("dialog").TextContent.ShouldContain("Проект находится в архиве"));
        cut.Find("dialog .join-dialog-footer").QuerySelectorAll("button").ShouldAllBe(b => !b.HasAttribute("disabled"));
        Navigation.History.ShouldBeEmpty();
    }

    private class FakeProjectAdminClient : IProjectAdminClient
    {
        public List<ProjectIdentification> Closed { get; } = [];
        public Exception? FailWith { get; set; }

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
