using JoinRpg.Common.Telegram;
using JoinRpg.Data.Interfaces;
using JoinRpg.DomainTypes.Posting;
using JoinRpg.Services.Interfaces.Notification;
using JoinRpg.Services.Interfaces.Posting;
using JoinRpg.Web.AdminTools.Advertisement;
using JoinRpg.WebPortal.Managers.AdminTools;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace JoinRpg.WebPortal.Managers.Test.AdminTools;

public class PostingChannelViewServiceTest
{
    private static readonly IReadOnlyCollection<TelegramBotChat> BotChats =
    [
        new TelegramBotChat(new TelegramChatId(-100111), "Канал А", TelegramChatKind.Channel),
        new TelegramBotChat(new TelegramChatId(-100222), "Канал Б", TelegramChatKind.Channel),
    ];

    private static readonly IReadOnlyCollection<TelegramBotChat> BotChatsWithForum =
    [
        .. BotChats,
        new TelegramBotChat(new TelegramChatId(-100333), "Форум В", TelegramChatKind.Supergroup),
    ];

    [Fact]
    public void FilterAvailable_ExcludesChatOfActiveChannel()
    {
        var chats = PostingChannelViewService.FilterAvailable(BotChats, [CreateChannel(-100111, isActive: true)]);

        chats.ShouldBe([new AvailableChatDto(new TelegramChatId(-100222), "Канал Б")]);
    }

    [Fact]
    public void FilterAvailable_ExcludesChatOfInactiveChannel()
    {
        // Неактивный канал тоже занимает chat id — иначе один чат можно завести дважды
        var chats = PostingChannelViewService.FilterAvailable(BotChats, [CreateChannel(-100111, isActive: false)]);

        chats.ShouldBe([new AvailableChatDto(new TelegramChatId(-100222), "Канал Б")]);
    }

    [Fact]
    public void FilterAvailable_KeepsChatWithOnlyThreadsUsed()
    {
        // В чате с занятой темой можно завести канал на другую тему
        var chats = PostingChannelViewService.FilterAvailable(BotChatsWithForum, [CreateChannel(-100333, isActive: true, messageThreadId: 7)]);

        chats.ShouldBe([
            new AvailableChatDto(new TelegramChatId(-100111), "Канал А"),
            new AvailableChatDto(new TelegramChatId(-100222), "Канал Б"),
            new AvailableChatDto(new TelegramChatId(-100333), "Форум В"),
        ]);
    }

    [Fact]
    public void FilterAvailable_KeepsSupergroupUsedWithoutThread()
    {
        // В супергруппе, занятой каналом без темы, можно завести канал на тему — как и разрешает EnsureCanCreate
        var chats = PostingChannelViewService.FilterAvailable(BotChatsWithForum, [CreateChannel(-100333, isActive: true)]);

        chats.ShouldContain(new AvailableChatDto(new TelegramChatId(-100333), "Форум В"));
    }

    [Fact]
    public void EnsureCanCreate_ThreadOfChatUsedWithoutThread_DoesNotThrow() =>
        Should.NotThrow(() =>
            PostingChannelViewService.EnsureCanCreate(new CreateChannelRequest(new TelegramChatId(-100333), "Канал", new TelegramMessageThreadId(7)),
                BotChatsWithForum, [CreateChannel(-100333, isActive: true)]));

    [Fact]
    public void EnsureCanCreate_GeneralTopic_Refuses()
    {
        var refusal = Should.Throw<PostingChannelActionRefusedException>(() =>
            PostingChannelViewService.EnsureCanCreate(new CreateChannelRequest(new TelegramChatId(-100333), "Канал", new TelegramMessageThreadId(1)),
                BotChatsWithForum, []));

        refusal.Message.ShouldBe("Номер 1 — общая тема форума: чтобы публиковать в неё, оставьте номер темы пустым");
    }

    [Fact]
    public void EnsureCanCreate_SupergroupAlreadyUsedWithoutThread_SuggestsThread()
    {
        var refusal = Should.Throw<PostingChannelActionRefusedException>(() =>
            PostingChannelViewService.EnsureCanCreate(new CreateChannelRequest(new TelegramChatId(-100333), "Канал"),
                BotChatsWithForum, [CreateChannel(-100333, isActive: true)]));

        refusal.Message.ShouldBe("Этот чат уже занят каналом рекламы — чтобы публиковать в тему форума, укажите номер темы");
    }

    [Fact]
    public void EnsureCanCreate_ThreadAlreadyUsed_Refuses()
    {
        var refusal = Should.Throw<PostingChannelActionRefusedException>(() =>
            PostingChannelViewService.EnsureCanCreate(new CreateChannelRequest(new TelegramChatId(-100333), "Канал", new TelegramMessageThreadId(7)),
                BotChatsWithForum, [CreateChannel(-100333, isActive: false, messageThreadId: 7)]));

        refusal.Message.ShouldBe("Эта тема чата уже занята каналом рекламы");
    }

    [Fact]
    public void EnsureCanCreate_OtherThreadOfUsedChat_DoesNotThrow() =>
        Should.NotThrow(() =>
            PostingChannelViewService.EnsureCanCreate(new CreateChannelRequest(new TelegramChatId(-100333), "Канал", new TelegramMessageThreadId(8)),
                BotChatsWithForum, [CreateChannel(-100333, isActive: true, messageThreadId: 7)]));

    [Fact]
    public void EnsureCanCreate_ThreadInNonSupergroup_Refuses()
    {
        var refusal = Should.Throw<PostingChannelActionRefusedException>(() =>
            PostingChannelViewService.EnsureCanCreate(new CreateChannelRequest(new TelegramChatId(-100111), "Канал", new TelegramMessageThreadId(7)), BotChats, []));

        refusal.Message.ShouldBe("Темы бывают только в супергруппах — уберите номер темы или выберите супергруппу");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void EnsureCanCreate_NonPositiveThread_Refuses(int messageThreadId)
    {
        var refusal = Should.Throw<PostingChannelActionRefusedException>(() =>
            PostingChannelViewService.EnsureCanCreate(new CreateChannelRequest(new TelegramChatId(-100333), "Канал", new TelegramMessageThreadId(messageThreadId)), BotChatsWithForum, []));

        refusal.Message.ShouldBe("Номер темы должен быть положительным");
    }

    [Fact]
    public void EnsureCanCreate_DisabledBot_Refuses()
    {
        var refusal = Should.Throw<PostingChannelActionRefusedException>(() =>
            PostingChannelViewService.EnsureCanCreate(new CreateChannelRequest(new TelegramChatId(-100111), "Канал"),
                botChats: null, []));

        refusal.Message.ShouldBe("Telegram-бот не настроен");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void EnsureCanCreate_EmptyName_Refuses(string name)
    {
        var refusal = Should.Throw<PostingChannelActionRefusedException>(() =>
            PostingChannelViewService.EnsureCanCreate(new CreateChannelRequest(new TelegramChatId(-100111), name), BotChats, []));

        refusal.Message.ShouldBe("Название канала не указано");
    }

    [Fact]
    public void EnsureCanCreate_ChatAlreadyUsed_Refuses()
    {
        var refusal = Should.Throw<PostingChannelActionRefusedException>(() =>
            PostingChannelViewService.EnsureCanCreate(new CreateChannelRequest(new TelegramChatId(-100111), "Канал"),
                BotChats, [CreateChannel(-100111, isActive: true)]));

        refusal.Message.ShouldBe("Этот чат уже занят каналом рекламы");
    }

    [Fact]
    public void EnsureCanCreate_ChatNotAvailableForBot_Refuses()
    {
        var refusal = Should.Throw<PostingChannelActionRefusedException>(() =>
            PostingChannelViewService.EnsureCanCreate(new CreateChannelRequest(new TelegramChatId(-100999), "Канал"), BotChats, []));

        refusal.Message.ShouldBe("Бот не состоит в этом чате или событие старше 24 часов — добавьте бота в чат и откройте диалог заново");
    }

    [Fact]
    public void EnsureCanCreate_ValidRequest_DoesNotThrow() =>
        Should.NotThrow(() =>
            PostingChannelViewService.EnsureCanCreate(new CreateChannelRequest(new TelegramChatId(-100111), "Канал"), BotChats, []));

    [Fact]
    public async Task CheckAccess_ChannelNotFound_ReturnsUnknown()
    {
        var service = CreateViewService(channel: null, controlService: new FakeChannelControlService(ChannelAccess.HasAccess));

        var result = await service.CheckAccess(new PostingChannelIdentification(42));

        result.Status.ShouldBe(nameof(ChannelAccessStatus.Unknown));
        result.Reason.ShouldBe("Канал не найден");
    }

    [Fact]
    public async Task CheckAccess_UnsupportedSettings_ReturnsUnknown()
    {
        var service = CreateViewService(CreateChannel(-100111, isActive: true), controlService: null);

        var result = await service.CheckAccess(new PostingChannelIdentification(1));

        result.Status.ShouldBe(nameof(ChannelAccessStatus.Unknown));
        result.Reason.ShouldBe("Вид канала не поддерживается");
    }

    [Fact]
    public async Task CheckAccess_DelegatesToControlServiceWithRequestAbortedToken()
    {
        var controlService = new FakeChannelControlService(new ChannelAccess(ChannelAccessStatus.NoPostingRights, "нет права"));
        using var cancellation = new CancellationTokenSource();
        var service = CreateViewService(CreateChannel(-100111, isActive: true), controlService, requestAborted: cancellation.Token);

        var result = await service.CheckAccess(new PostingChannelIdentification(1));

        result.Status.ShouldBe(nameof(ChannelAccessStatus.NoPostingRights));
        result.Reason.ShouldBe("нет права");
        controlService.CancellationToken.ShouldBe(cancellation.Token);
    }

    [Fact]
    public async Task GetAvailableChats_UsesRequestAbortedToken()
    {
        var botInfo = new FakeBotInfoProvider(new TelegramRecentChatsDisabled());
        using var cancellation = new CancellationTokenSource();
        var service = CreateViewService(channel: null, controlService: null, botInfo, cancellation.Token);

        _ = await service.GetAvailableChats();

        botInfo.CancellationToken.ShouldBe(cancellation.Token);
    }

    [Fact]
    public async Task GetAvailableChats_Disabled_ReturnsDisabledWithoutBotName()
    {
        var service = CreateViewService(channel: null, controlService: null, new FakeBotInfoProvider(new TelegramRecentChatsDisabled()));

        var result = await service.GetAvailableChats();

        result.Enabled.ShouldBeFalse();
        result.BotName.ShouldBeNull();
        result.Chats.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetAvailableChats_Succeeded_ReturnsBotNameAndChats()
    {
        var service = CreateViewService(channel: null, controlService: null, new FakeBotInfoProvider(new TelegramRecentChatsSucceeded(BotChats)));

        var result = await service.GetAvailableChats();

        result.Enabled.ShouldBeTrue();
        result.BotName.ShouldBe("testbot");
        result.Chats.ShouldBe([
            new AvailableChatDto(new TelegramChatId(-100111), "Канал А"),
            new AvailableChatDto(new TelegramChatId(-100222), "Канал Б"),
        ]);
    }

    [Fact]
    public async Task GetAvailableChats_Failed_Throws()
    {
        var error = new TelegramError(TelegramErrorKind.TemporaryUnavailable, 502, null, "Bad Gateway", null);
        var service = CreateViewService(channel: null, controlService: null, new FakeBotInfoProvider(new TelegramRecentChatsFailed(error)));

        var exception = await Should.ThrowAsync<InvalidOperationException>(service.GetAvailableChats());

        exception.Message.ShouldContain("Bad Gateway");
    }

    private static PostingChannelViewService CreateViewService(
        PostingChannelInfo? channel,
        IChannelControlService? controlService,
        FakeBotInfoProvider? botInfo = null,
        CancellationToken requestAborted = default) =>
        new(
            new FakeTelegramServiceFactory(botInfo ?? new FakeBotInfoProvider(new TelegramRecentChatsDisabled())),
            Options.Create(new TelegramLoginOptions { BotName = "testbot", BotId = 1, BotSecret = "secret" }),
            new FakePostingChannelRepository(channel),
            unitOfWork: null!, // CheckAccess и GetAvailableChats не трогают UnitOfWork
            new FakeChannelControlServiceFactory(controlService),
            new HttpContextAccessor
            {
                HttpContext = new DefaultHttpContext { RequestAborted = requestAborted },
            });

    private sealed class FakeTelegramServiceFactory(ITelegramBotInfoProvider botInfo) : ITelegramServiceFactory
    {
        public ITelegramSender GetSender(TelegramBotKey? botKey = null) => throw new NotSupportedException();

        public ITelegramBotInfoProvider GetBotInfo(TelegramBotKey? botKey = null) => botInfo;
    }

    private sealed class FakeBotInfoProvider(TelegramRecentChatsResult recentChats) : ITelegramBotInfoProvider
    {
        public CancellationToken CancellationToken { get; private set; }

        public Task<TelegramRecentChatsResult> GetRecentChatsAsync(CancellationToken cancellationToken = default)
        {
            CancellationToken = cancellationToken;
            return Task.FromResult(recentChats);
        }

        public Task<TelegramBotInfoResult> GetMeAsync(CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<TelegramChatAccessResult> CheckAccessAsync(TelegramChatId chatId, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }

    private sealed class FakePostingChannelRepository(PostingChannelInfo? channel) : IPostingChannelRepository
    {
        public Task<PostingChannelInfo?> GetChannel(PostingChannelIdentification channelId) => Task.FromResult(channel);

        public Task<IReadOnlyCollection<PostingChannelInfo>> GetAllChannels()
            => Task.FromResult<IReadOnlyCollection<PostingChannelInfo>>([]);
    }

    private sealed class FakeChannelControlServiceFactory(IChannelControlService? controlService) : IChannelControlServiceFactory
    {
        public IChannelControlService? Create(PostingChannelSettings settings) => controlService;
    }

    private sealed class FakeChannelControlService(ChannelAccess access) : IChannelControlService
    {
        public CancellationToken CancellationToken { get; private set; }

        public Task<ChannelAccess> CheckAccess(CancellationToken cancellationToken)
        {
            CancellationToken = cancellationToken;
            return Task.FromResult(access);
        }
    }

    private static PostingChannelInfo CreateChannel(long chatId, bool isActive, int? messageThreadId = null) =>
        new(
            new PostingChannelIdentification(1),
            "Существующий",
            BoundProjectId: null,
            new TelegramChannelSettings(new TelegramChatId(chatId), TelegramMessageThreadId.FromOptional(messageThreadId)),
            isActive);
}
