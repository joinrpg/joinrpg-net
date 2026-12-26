using AngleSharp.Dom;
using Bunit;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.WebComponents;
using JoinRpg.DomainTypes.SiteBanners;
using JoinRpg.Web.AdminTools.SiteBanners;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Xunit;

namespace JoinRpg.Web.AdminTools.Test.SiteBanners;

/// <summary>
/// Админка баннеров (ADR034).
/// </summary>
public class SiteBannersPanelTest : BunitContext
{
    private readonly FakeSiteBannerClient client = new();

    public SiteBannersPanelTest()
    {
        Services.AddSingleton<ISiteBannerClient>(client);
        Services.AddSingleton<IUriLocator<UserLinkViewModel>>(new FakeUserLinkLocator());
        Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        JSInterop.Mode = JSRuntimeMode.Loose;
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
    }

    [Fact]
    public void OnlyCurrentBanner_HasActions()
    {
        client.Items =
        [
            Banner(3, "Текущий", isCurrent: true),
            Banner(2, "Снятый", withdrawnAt: DateTimeOffset.UtcNow),
            Banner(1, "Старый"),
        ];

        var cut = RenderPanel();

        var rows = cut.FindAll(".join-item-list-panel__item");
        rows.Count.ShouldBe(3);
        rows[0].TextContent.ShouldContain("Показывается");
        rows[0].QuerySelectorAll("button").Length.ShouldBeGreaterThan(0);
        rows[1].TextContent.ShouldContain("Снят");
        rows[1].QuerySelectorAll("button").ShouldBeEmpty();
        rows[2].TextContent.ShouldContain("Заменён новым");
        rows[2].QuerySelectorAll("button").ShouldBeEmpty();
    }

    // Иначе админ решил бы, что баннер не опубликован, и опубликовал бы второй
    [Fact]
    public void PublishedButListNotReloaded_DoesNotClaimPublishFailed()
    {
        var cut = RenderPanel();
        client.OnMutation = () => client.Failure = new HttpRequestException();

        Publish(cut, "Работы ночью");

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Не удалось обновить список"));
        cut.Markup.ShouldNotContain("Не удалось опубликовать баннер");
        client.Published.ShouldBe(["Работы ночью"]);
    }

    [Fact]
    public void PublishFailed_TextIsKeptForRetry()
    {
        var cut = RenderPanel();
        client.OnMutation = () => throw new HttpRequestException("secret details");

        Publish(cut, "Работы ночью");
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Не удалось опубликовать баннер"));
        cut.Markup.ShouldNotContain("secret details");
        Button(cut, "Новый баннер").Click();

        cut.WaitForAssertion(() => cut.Find("textarea").GetAttribute("value").ShouldBe("Работы ночью"));
    }

    [Fact]
    public void ChangeRefused_BecauseBannerWithdrawn_TextIsOfferedForNewBanner()
    {
        client.Items = [Banner(1, "Текст", isCurrent: true)];
        var cut = RenderPanel();
        client.OnMutation = () =>
        {
            client.Items = [Banner(1, "Текст", withdrawnAt: DateTimeOffset.UtcNow)];
            throw new ServerProblemException("Уже снят");
        };

        Button(cut, "Изменить").Click();
        cut.Find("textarea").Change("Длинный новый текст");
        AnswerDialog(cut, "Сохранить");
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Уже снят"));
        Button(cut, "Новый баннер").Click();

        cut.WaitForAssertion(() => cut.Find("textarea").GetAttribute("value").ShouldBe("Длинный новый текст"));
    }

    [Fact]
    public void WithdrawRefused_ReloadsListAndShowsReason()
    {
        client.Items = [Banner(1, "Текст", isCurrent: true)];
        var cut = RenderPanel();
        client.OnMutation = () =>
        {
            client.Items = [Banner(1, "Текст", withdrawnAt: DateTimeOffset.UtcNow)];
            throw new ServerProblemException("Уже снят");
        };

        Button(cut, "Снять").Click();
        AnswerDialog(cut, "Снять");

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Уже снят"));
        cut.FindAll(".join-item-list-panel__item button").ShouldBeEmpty();
    }

    private IRenderedComponent<SiteBannersPanel> RenderPanel() => Render<SiteBannersPanel>(p => p.Add(x => x.Model, client.Items));

    private static void Publish(IRenderedComponent<SiteBannersPanel> cut, string text)
    {
        Button(cut, "Новый баннер").Click();
        cut.Find("textarea").Change(text);
        AnswerDialog(cut, "Опубликовать");
    }

    private static IElement Button(IRenderedComponent<SiteBannersPanel> cut, string label)
        => cut.FindAll("button").Single(b => b.TextContent.Contains(label) && b.Closest("dialog") is null);

    /// <summary>Нажимает кнопку диалога и шлёт событие close, которое в браузере приходит от самого окна.</summary>
    private static void AnswerDialog(IRenderedComponent<SiteBannersPanel> cut, string label)
    {
        IElement DialogButton() => cut.FindAll("dialog button").Single(b => b.TextContent.Contains(label));

        DialogButton().Click();
        DialogButton().Closest("dialog").ShouldNotBeNull().TriggerEvent("onclose", EventArgs.Empty);
    }

    private static SiteBannerViewModel Banner(int id, string text, bool isCurrent = false, DateTimeOffset? withdrawnAt = null) => new(
        new SiteBannerIdentification(id), text, TextHtml: text, DateTimeOffset.UtcNow,
        new UserLinkViewModel(new UserIdentification(1), "Админ", ViewMode.Show), withdrawnAt, isCurrent);

    private sealed class FakeUserLinkLocator : IUriLocator<UserLinkViewModel>
    {
        public Uri GetUri(UserLinkViewModel target) => new($"https://test/user/{target.UserId?.Value}");
    }

    private sealed class FakeSiteBannerClient : ISiteBannerClient
    {
        public IReadOnlyList<SiteBannerViewModel> Items { get; set; } = [];
        public Exception? Failure { get; set; }

        public Task<IReadOnlyList<SiteBannerViewModel>> GetLatest()
            => Failure is null ? Task.FromResult(Items) : Task.FromException<IReadOnlyList<SiteBannerViewModel>>(Failure);

        public Action? OnMutation { get; set; }
        public List<string> Published { get; } = [];

        public Task Publish(SiteBannerTextRequest request)
        {
            Published.Add(request.Text);
            return Mutate();
        }

        public Task ChangeText(SiteBannerIdentification bannerId, SiteBannerTextRequest request) => Mutate();
        public Task Withdraw(SiteBannerIdentification bannerId) => Mutate();

        private Task Mutate()
        {
            OnMutation?.Invoke();
            return Task.CompletedTask;
        }
    }
}
