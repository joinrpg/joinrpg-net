using System.Reflection;
using JoinRpg.Common.Telegram;
using JoinRpg.Data.Interfaces;
using JoinRpg.Data.Write.Interfaces;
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
    private static readonly TelegramChatInfo Channel = new(new TelegramChatId(-100111), "Канал А", TelegramChatKind.Channel, IsForum: false);
    private static readonly TelegramChatInfo Forum = new(new TelegramChatId(-100333), "Форум В", TelegramChatKind.Supergroup, IsForum: true);
    private static readonly TelegramChatInfo SupergroupWithoutForum = new(new TelegramChatId(-100444), "Супергруппа Г", TelegramChatKind.Supergroup, IsForum: false);

    private static TelegramSendTarget ForumTopic(int thread) => new(Forum.ChatId, new TelegramMessageThreadId(thread));

    [Fact]
    public void GetThread_ForumLinkWithOneNumber_IsTopic() =>
        PostingChannelViewService.GetThread(Link(first: 7), Forum).ShouldBe(new TelegramMessageThreadId(7));

    [Fact]
    public void GetThread_ForumMessageInTopic_IsTopic() =>
        PostingChannelViewService.GetThread(Link(first: 7, second: 100), Forum).ShouldBe(new TelegramMessageThreadId(7));

    [Fact]
    public void GetThread_ThreadParameter_WinsOverPath() =>
        PostingChannelViewService.GetThread(Link(first: 100, thread: 7), Forum).ShouldBe(new TelegramMessageThreadId(7));

    [Fact]
    public void GetThread_GeneralTopic_IsNoThread() =>
        PostingChannelViewService.GetThread(Link(first: 1), Forum).ShouldBeNull();

    [Fact]
    public void GetThread_ForumWithoutNumbers_IsNoThread() =>
        PostingChannelViewService.GetThread(Link(), Forum).ShouldBeNull();

    [Fact]
    public void GetThread_MessageInChannel_IsNoThread() =>
        PostingChannelViewService.GetThread(Link(first: 7), Channel).ShouldBeNull();

    [Fact]
    public void GetThread_MessageInSupergroupWithoutForum_IsNoThread() =>
        PostingChannelViewService.GetThread(Link(first: 7, thread: 3), SupergroupWithoutForum).ShouldBeNull();

    [Fact]
    public void EnsureCanCreate_ValidChannel_DoesNotThrow() =>
        Should.NotThrow(() => PostingChannelViewService.EnsureCanCreate(Channel.ChatId, Channel, TelegramChatAccessStatus.Allowed, []));

    [Fact]
    public void EnsureCanCreate_UnknownAccess_DoesNotThrow() =>
        Should.NotThrow(() => PostingChannelViewService.EnsureCanCreate(Channel.ChatId, Channel, TelegramChatAccessStatus.Unknown, []));

    [Fact]
    public void EnsureCanCreate_NotMember_Refuses() =>
        Refusal(() => PostingChannelViewService.EnsureCanCreate(Channel.ChatId, Channel, TelegramChatAccessStatus.NotMember, [], " @testbot"))
            .ShouldBe("Бот не состоит в этом чате — добавьте бота @testbot в канал или чат и попробуйте снова");

    [Fact]
    public void EnsureCanCreate_NoPostingRights_Refuses() =>
        Refusal(() => PostingChannelViewService.EnsureCanCreate(Channel.ChatId, Channel, TelegramChatAccessStatus.NoPostingRights, []))
            .ShouldBe("У бота нет прав публиковать в этом чате — в канале сделайте его администратором с правом публикации сообщений");

    [Fact]
    public void EnsureCanCreate_ChatAlreadyUsed_Refuses() =>
        Refusal(() => PostingChannelViewService.EnsureCanCreate(Channel.ChatId, Channel, TelegramChatAccessStatus.Allowed, [CreateChannel(Channel.ChatId)]))
            .ShouldBe("Этот чат уже занят каналом рекламы");

    [Fact]
    public void EnsureCanCreate_ChatUsedByInactiveChannel_Refuses() =>
        // Неактивный канал тоже занимает адресат — иначе один чат можно завести дважды
        Refusal(() => PostingChannelViewService.EnsureCanCreate(Channel.ChatId, Channel, TelegramChatAccessStatus.Allowed, [CreateChannel(Channel.ChatId, isActive: false)]))
            .ShouldBe("Этот чат уже занят каналом рекламы");

    [Fact]
    public void EnsureCanCreate_ForumAlreadyUsedWithoutThread_SuggestsTopicLink() =>
        Refusal(() => PostingChannelViewService.EnsureCanCreate(Forum.ChatId, Forum, TelegramChatAccessStatus.Allowed, [CreateChannel(Forum.ChatId)]))
            .ShouldBe("Этот чат уже занят каналом рекламы — чтобы публиковать в тему форума, дайте ссылку на тему");

    [Fact]
    public void EnsureCanCreate_TopicOfChatUsedWithoutThread_DoesNotThrow() =>
        Should.NotThrow(() => PostingChannelViewService.EnsureCanCreate(ForumTopic(7), Forum, TelegramChatAccessStatus.Allowed, [CreateChannel(Forum.ChatId)]));

    [Fact]
    public void EnsureCanCreate_TopicAlreadyUsed_Refuses() =>
        Refusal(() => PostingChannelViewService.EnsureCanCreate(ForumTopic(7), Forum, TelegramChatAccessStatus.Allowed, [CreateChannel(Forum.ChatId, messageThreadId: 7)]))
            .ShouldBe("Эта тема чата уже занята каналом рекламы");

    [Fact]
    public void EnsureCanCreate_OtherTopicOfUsedChat_DoesNotThrow() =>
        Should.NotThrow(() => PostingChannelViewService.EnsureCanCreate(ForumTopic(8), Forum, TelegramChatAccessStatus.Allowed, [CreateChannel(Forum.ChatId, messageThreadId: 7)]));

    [Fact]
    public void EnsureCanCreate_TopicInChatWithoutForum_Refuses() =>
        Refusal(() => PostingChannelViewService.EnsureCanCreate(
                new TelegramSendTarget(SupergroupWithoutForum.ChatId, new TelegramMessageThreadId(7)), SupergroupWithoutForum, TelegramChatAccessStatus.Allowed, []))
            .ShouldBe("В этом чате нет тем — дайте ссылку на сам чат");

    [Fact]
    public void EnsureCanCreate_GeneralTopic_Refuses() =>
        Refusal(() => PostingChannelViewService.EnsureCanCreate(ForumTopic(1), Forum, TelegramChatAccessStatus.Allowed, []))
            .ShouldBe("Тема 1 — общая тема форума: чтобы публиковать в неё, дайте ссылку на сам чат");

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void EnsureCanCreate_NonPositiveThread_Refuses(int thread) =>
        Refusal(() => PostingChannelViewService.EnsureCanCreate(ForumTopic(thread), Forum, TelegramChatAccessStatus.Allowed, []))
            .ShouldBe("Номер темы должен быть положительным");

    [Fact]
    public async Task ResolveLink_TopicLinkByUsername_ResolvesChatAndTopic()
    {
        var botInfo = new FakeBotInfoProvider(new TelegramChatInfoSucceeded(Forum));
        using var cancellation = new CancellationTokenSource();
        var service = CreateViewService(botInfo: botInfo, requestAborted: cancellation.Token);

        var result = await service.ResolveLink("https://t.me/forum_v/7/100");

        result.ShouldBe(new ResolvedTelegramTargetDto(ForumTopic(7), "Форум В"));
        botInfo.RequestedUsername.ShouldBe("forum_v");
        botInfo.AccessCheckedFor.ShouldBe(Forum.ChatId);
        botInfo.CancellationToken.ShouldBe(cancellation.Token);
    }

    [Fact]
    public async Task ResolveLink_PrivateLink_RequestsChatById()
    {
        var botInfo = new FakeBotInfoProvider(new TelegramChatInfoSucceeded(Forum));
        var service = CreateViewService(botInfo: botInfo);

        var result = await service.ResolveLink("t.me/c/333/7");

        result.Target.ShouldBe(ForumTopic(7));
        botInfo.RequestedChatId.ShouldBe(new TelegramChatId(-1000000000333));
    }

    [Fact]
    public async Task ResolveLink_ChatNotFound_RefusesWithBotName()
    {
        var service = CreateViewService(botInfo: new FakeBotInfoProvider(new TelegramChatInfoNotFound()));

        var refusal = await Should.ThrowAsync<PostingChannelActionRefusedException>(service.ResolveLink("@unknown_chat"));

        refusal.Message.ShouldBe("Бот не видит этот чат — добавьте бота @testbot в канал или чат и попробуйте снова");
    }

    [Fact]
    public async Task ResolveLink_DisabledBot_Refuses()
    {
        var service = CreateViewService(botInfo: new FakeBotInfoProvider(new TelegramChatInfoDisabled()));

        var refusal = await Should.ThrowAsync<PostingChannelActionRefusedException>(service.ResolveLink("@channel_a"));

        refusal.Message.ShouldBe("Telegram-бот не настроен");
    }

    [Fact]
    public async Task ResolveLink_TelegramFailure_Throws()
    {
        var error = new TelegramError(TelegramErrorKind.TemporaryUnavailable, 502, null, "Bad Gateway", null);
        var service = CreateViewService(botInfo: new FakeBotInfoProvider(new TelegramChatInfoFailed(error)));

        var exception = await Should.ThrowAsync<InvalidOperationException>(service.ResolveLink("@channel_a"));

        exception.Message.ShouldContain("Bad Gateway");
    }

    [Fact]
    public async Task ResolveLink_UsedChat_Refuses()
    {
        var service = CreateViewService(
            botInfo: new FakeBotInfoProvider(new TelegramChatInfoSucceeded(Channel)),
            existing: [CreateChannel(Channel.ChatId)]);

        var refusal = await Should.ThrowAsync<PostingChannelActionRefusedException>(service.ResolveLink("@channel_a"));

        refusal.Message.ShouldBe("Этот чат уже занят каналом рекламы");
    }

    [Fact]
    public async Task CreateChannel_ChecksChatById()
    {
        var botInfo = new FakeBotInfoProvider(new TelegramChatInfoSucceeded(Forum), TelegramChatAccessStatus.NotMember);
        var service = CreateViewService(botInfo: botInfo);

        var refusal = await Should.ThrowAsync<PostingChannelActionRefusedException>(
            service.CreateChannel(new CreateChannelRequest(ForumTopic(7), "Канал")));

        refusal.Message.ShouldStartWith("Бот не состоит в этом чате");
        botInfo.RequestedChatId.ShouldBe(Forum.ChatId);
    }

    [Fact]
    public async Task CreateChannel_Topic_SavesChatAndTopic()
    {
        var unitOfWork = RecordingUnitOfWork.Create();
        var service = CreateViewService(botInfo: new FakeBotInfoProvider(new TelegramChatInfoSucceeded(Forum)), unitOfWork: unitOfWork);

        await service.CreateChannel(new CreateChannelRequest(ForumTopic(7), "  Тема форума  "));

        var recording = (RecordingUnitOfWork)(object)unitOfWork;
        recording.Created.ShouldBe([("Тема форума", new TelegramChannelSettings(Forum.ChatId, new TelegramMessageThreadId(7)))]);
        recording.SaveCalls.ShouldBe(1);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task CreateChannel_EmptyName_Refuses(string name)
    {
        var service = CreateViewService(botInfo: new FakeBotInfoProvider(new TelegramChatInfoSucceeded(Channel)));

        var refusal = await Should.ThrowAsync<PostingChannelActionRefusedException>(
            service.CreateChannel(new CreateChannelRequest(Channel.ChatId, name)));

        refusal.Message.ShouldBe("Название канала не указано");
    }

    [Fact]
    public async Task CheckAccess_ChannelNotFound_ReturnsUnknown()
    {
        var service = CreateViewService(controlService: new FakeChannelControlService(ChannelAccess.HasAccess));

        var result = await service.CheckAccess(new PostingChannelIdentification(42));

        result.Status.ShouldBe(nameof(ChannelAccessStatus.Unknown));
        result.Reason.ShouldBe("Канал не найден");
    }

    [Fact]
    public async Task CheckAccess_UnsupportedSettings_ReturnsUnknown()
    {
        var service = CreateViewService(CreateChannel(Channel.ChatId));

        var result = await service.CheckAccess(new PostingChannelIdentification(1));

        result.Status.ShouldBe(nameof(ChannelAccessStatus.Unknown));
        result.Reason.ShouldBe("Вид канала не поддерживается");
    }

    [Fact]
    public async Task CheckAccess_DelegatesToControlServiceWithRequestAbortedToken()
    {
        var controlService = new FakeChannelControlService(new ChannelAccess(ChannelAccessStatus.NoPostingRights, "нет права"));
        using var cancellation = new CancellationTokenSource();
        var service = CreateViewService(CreateChannel(Channel.ChatId), controlService, requestAborted: cancellation.Token);

        var result = await service.CheckAccess(new PostingChannelIdentification(1));

        result.Status.ShouldBe(nameof(ChannelAccessStatus.NoPostingRights));
        result.Reason.ShouldBe("нет права");
        controlService.CancellationToken.ShouldBe(cancellation.Token);
    }

    private static string Refusal(Action action) => Should.Throw<PostingChannelActionRefusedException>(action).Message;

    private static TelegramLink Link(int? first = null, int? second = null, int? thread = null)
        => new(null, "chat", first, second, thread);

    private static PostingChannelViewService CreateViewService(
        PostingChannelInfo? channel = null,
        IChannelControlService? controlService = null,
        FakeBotInfoProvider? botInfo = null,
        IReadOnlyCollection<PostingChannelInfo>? existing = null,
        IUnitOfWork? unitOfWork = null,
        CancellationToken requestAborted = default) =>
        new(
            new FakeTelegramServiceFactory(botInfo ?? new FakeBotInfoProvider(new TelegramChatInfoDisabled())),
            Options.Create(new TelegramLoginOptions { BotName = "testbot", BotId = 1, BotSecret = "secret" }),
            new FakePostingChannelRepository(channel, existing ?? []),
            unitOfWork ?? RecordingUnitOfWork.Create(),
            new FakeChannelControlServiceFactory(controlService),
            new HttpContextAccessor
            {
                HttpContext = new DefaultHttpContext { RequestAborted = requestAborted },
            });

    /// <summary>Пишет созданные каналы и вызовы сохранения; прочие члены IUnitOfWork сервису не нужны.</summary>
    public class RecordingUnitOfWork : DispatchProxy, IPostingChannelWriteRepository
    {
        public List<(string Name, TelegramChannelSettings Settings)> Created { get; } = [];
        public int SaveCalls { get; private set; }

        public static IUnitOfWork Create() => DispatchProxy.Create<IUnitOfWork, RecordingUnitOfWork>();

        public void CreateChannel(string name, TelegramChannelSettings settings) => Created.Add((name, settings));

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            switch (targetMethod?.Name)
            {
                case nameof(IUnitOfWork.GetPostingChannelWriteRepository):
                    return this;
                case nameof(IUnitOfWork.SaveChangesAsync):
                    SaveCalls++;
                    return Task.CompletedTask;
                default:
                    throw new NotSupportedException(targetMethod?.Name);
            }
        }
    }

    private sealed class FakeTelegramServiceFactory(ITelegramBotInfoProvider botInfo) : ITelegramServiceFactory
    {
        public ITelegramSender GetSender(TelegramBotKey? botKey = null) => throw new NotSupportedException();

        public ITelegramBotInfoProvider GetBotInfo(TelegramBotKey? botKey = null) => botInfo;
    }

    private sealed class FakeBotInfoProvider(
        TelegramChatInfoResult chat,
        TelegramChatAccessStatus access = TelegramChatAccessStatus.Allowed) : ITelegramBotInfoProvider
    {
        public CancellationToken CancellationToken { get; private set; }
        public string? RequestedUsername { get; private set; }
        public TelegramChatId? RequestedChatId { get; private set; }
        public TelegramChatId? AccessCheckedFor { get; private set; }

        public Task<TelegramChatInfoResult> GetChatAsync(TelegramChatId chatId, CancellationToken cancellationToken = default)
        {
            RequestedChatId = chatId;
            CancellationToken = cancellationToken;
            return Task.FromResult(chat);
        }

        public Task<TelegramChatInfoResult> GetChatAsync(string username, CancellationToken cancellationToken = default)
        {
            RequestedUsername = username;
            CancellationToken = cancellationToken;
            return Task.FromResult(chat);
        }

        public Task<TelegramChatAccessResult> CheckAccessAsync(TelegramChatId chatId, CancellationToken cancellationToken = default)
        {
            AccessCheckedFor = chatId;
            return Task.FromResult<TelegramChatAccessResult>(new TelegramChatAccessSucceeded(access));
        }

        public Task<TelegramRecentChatsResult> GetRecentChatsAsync(CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<TelegramBotInfoResult> GetMeAsync(CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }

    private sealed class FakePostingChannelRepository(
        PostingChannelInfo? channel,
        IReadOnlyCollection<PostingChannelInfo> existing) : IPostingChannelRepository
    {
        public Task<PostingChannelInfo?> GetChannel(PostingChannelIdentification channelId) => Task.FromResult(channel);

        public Task<IReadOnlyCollection<PostingChannelInfo>> GetAllChannels() => Task.FromResult(existing);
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

    private static PostingChannelInfo CreateChannel(TelegramChatId chatId, bool isActive = true, int? messageThreadId = null) =>
        new(
            new PostingChannelIdentification(1),
            "Существующий",
            BoundProjectId: null,
            new TelegramChannelSettings(chatId, TelegramMessageThreadId.FromOptional(messageThreadId)),
            isActive);
}
