using Bunit;
using JoinRpg.Common.PrimitiveTypes;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Xunit;

namespace JoinRpg.Web.AdminTools.Test;

/// <summary>
/// Подписи панели — текст, а не фальшивые кнопки Bootstrap (<c>a.btn.disabled</c> с <c>href="#"</c>)
/// внутри группы: такие «кнопки» фокусировались и по нажатию уводили в начало страницы.
/// </summary>
public class AdminUserActionsPanelTest : BunitContext
{
    private static readonly UserIdentification UserId = new(42);

    public AdminUserActionsPanelTest()
    {
        Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private IRenderedComponent<AdminUserActionsPanel> RenderPanel(DateOnly? birthDate)
    {
        Services.AddSingleton<IUserAdminClient>(new FakeUserAdminClient(
            new UserAdminPanelViewModel(IsAdmin: false, IsVerifiedUser: false, HasVkLink: false, IsVkOnlyLoginMethod: false, birthDate)));
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        return Render<AdminUserActionsPanel>(p => p
            .Add(x => x.UserId, UserId)
            .Add(x => x.LogLink, new Uri("https://test/logs")));
    }

    [Fact]
    public void Groups_ContainOnlyButtons_NoFakeBootstrapButtons()
    {
        var cut = RenderPanel(new DateOnly(2000, 1, 2));

        var groups = cut.FindAll("[role=group]");
        groups.ShouldNotBeEmpty();
        foreach (var group in groups)
        {
            group.QuerySelectorAll(".btn").ShouldBeEmpty();
            group.QuerySelectorAll("a[href='#']").ShouldBeEmpty();
        }
    }

    [Fact]
    public void Title_LabelsActionsGroup()
    {
        var cut = RenderPanel(birthDate: null);

        var title = cut.Find("h3");
        title.TextContent.ShouldBe("Функции администратора");
        var titleId = title.Id.ShouldNotBeNull();
        cut.FindAll("[role=group]")[0].GetAttribute("aria-labelledby").ShouldBe(titleId);
    }

    [Theory]
    [InlineData(null, "Дата рождения: не указана")]
    [InlineData("2000-01-02", "Дата рождения: 02.01.2000")]
    public void BirthDate_IsTextOutsideGroups(string? birthDate, string expected)
    {
        var cut = RenderPanel(birthDate is null ? null : DateOnly.Parse(birthDate, System.Globalization.CultureInfo.InvariantCulture));

        var description = cut.Find(".join-description");
        description.TextContent.Trim().ShouldBe(expected);
        description.Closest("[role=group]").ShouldBeNull();
    }

    private class FakeUserAdminClient(UserAdminPanelViewModel panel) : IUserAdminClient
    {
        public Task<UserAdminPanelViewModel> GetAdminPanel(UserIdentification userId) => Task.FromResult(panel);
        public Task RemoveVkLink(UserIdentification userId) => Task.CompletedTask;
        public Task SetAdminFlag(UserIdentification userId, bool value) => Task.CompletedTask;
        public Task SetVerificationFlag(UserIdentification userId, bool value) => Task.CompletedTask;
        public Task ChangeEmail(UserIdentification userId, string newEmail) => Task.CompletedTask;
        public Task SetBirthDate(UserIdentification userId, DateOnly? birthDate) => Task.CompletedTask;
    }
}
