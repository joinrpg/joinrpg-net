using Bunit;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DomainTypes.Posting;
using JoinRpg.Web.AdminTools.Advertisement;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Xunit;

namespace JoinRpg.Web.AdminTools.Test.Advertisement;

/// <summary>
/// Бейдж «Есть доступ» в строке грида каналов рекламы: сам ходит на сервер и показывает
/// «Проверяется…» → результат проверки доступа бота к каналу.
/// </summary>
public class ChannelAccessBadgeTest : BunitContext
{
    private static readonly PostingChannelInfo Channel = new(
        new PostingChannelIdentification(1),
        "Канал",
        BoundProjectId: null,
        new TelegramChannelSettings(new TelegramChatId(-100111)),
        IsActive: true);

    private readonly FakePostingChannelClient client = new();

    public ChannelAccessBadgeTest()
    {
        Services.AddSingleton<IPostingChannelClient>(client);
        Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
    }

    [Fact]
    public void Badge_Initially_ShowsChecking()
    {
        var pending = new TaskCompletionSource<ChannelAccessDto>();
        client.CheckAccessHandler = () => pending.Task;

        var cut = RenderBadge();

        cut.Markup.ShouldContain("Проверяется");
    }

    [Fact]
    public void Badge_Prerender_DoesNotCallServer()
    {
        // При WebAssemblyPrerendered пререндер выполняет lifecycle на сервере: проверка
        // доступа там недопустима (блокирует отдачу страницы вызовами Telegram API,
        // а результат всё равно выбрасывается) — проверяет только интерактивный WASM
        SetRendererInfo(new RendererInfo("Server", isInteractive: false));

        var cut = RenderBadge();

        cut.Markup.ShouldContain("Проверяется");
        client.CheckAccessCalls.ShouldBe(0);
    }

    [Fact]
    public void Badge_HasAccess_ShowsSuccess()
    {
        client.CheckAccessHandler = () => Task.FromResult(new ChannelAccessDto("HasAccess", null));

        var cut = RenderBadge();

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Доступ есть"));
    }

    [Fact]
    public void Badge_NoPostingRights_ShowsDangerWithReason()
    {
        client.CheckAccessHandler = () => Task.FromResult(new ChannelAccessDto("NoPostingRights", "бот выгнан"));

        var cut = RenderBadge();

        cut.WaitForAssertion(() =>
        {
            cut.Markup.ShouldContain("Нет доступа");
            cut.Markup.ShouldContain("бот выгнан");
        });
    }

    [Fact]
    public void Badge_Unknown_ShowsWarning()
    {
        client.CheckAccessHandler = () => Task.FromResult(new ChannelAccessDto("Unknown", "таймаут"));

        var cut = RenderBadge();

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Ошибка проверки"));
    }

    [Fact]
    public void Badge_RequestFails_ShowsWarning()
    {
        client.CheckAccessHandler = () => Task.FromException<ChannelAccessDto>(new HttpRequestException("сеть упала"));

        var cut = RenderBadge();

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Ошибка проверки"));
    }

    private IRenderedComponent<ChannelAccessBadge> RenderBadge()
        => Render<ChannelAccessBadge>(parameters => parameters.Add(x => x.Channel, Channel));

    private sealed class FakePostingChannelClient : IPostingChannelClient
    {
        public Func<Task<ChannelAccessDto>> CheckAccessHandler { get; set; } = () => Task.FromResult(new ChannelAccessDto("Unknown", null));

        public int CheckAccessCalls { get; private set; }

        public Task<ChannelAccessDto> CheckAccess(PostingChannelIdentification channelId)
        {
            CheckAccessCalls++;
            return CheckAccessHandler();
        }

        public Task<ResolvedTelegramTargetDto> ResolveLink(string link) => throw new NotSupportedException();

        public Task CreateChannel(CreateChannelRequest request) => throw new NotSupportedException();
    }
}
