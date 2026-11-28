using JoinRpg.Data.Interfaces;
using JoinRpg.DomainTypes.Posting;
using JoinRpg.Services.Interfaces.Notification;
using JoinRpg.Services.Interfaces.Posting;
using JoinRpg.Web.AdminTools.Advertisement;
using JoinRpg.WebPortal.Managers.AdminTools;

namespace JoinRpg.WebPortal.Managers.Test.AdminTools;

public class PostingChannelViewServiceTest
{
    private static readonly TelegramBotChatsResult BotChats = new(true, "testbot",
        [new TelegramBotChat(new TelegramChatId(-100111), "Канал А"), new TelegramBotChat(new TelegramChatId(-100222), "Канал Б")]);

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
    public void EnsureCanCreate_DisabledBot_Refuses()
    {
        var refusal = Should.Throw<PostingChannelActionRefusedException>(() =>
            PostingChannelViewService.EnsureCanCreate(new CreateChannelRequest(new TelegramChatId(-100111), "Канал"),
                TelegramBotChatsResult.Disabled, []));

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
    public async Task CheckAccess_DelegatesToControlService()
    {
        var controlService = new FakeChannelControlService(new ChannelAccess(ChannelAccessStatus.NoPostingRights, "нет права"));
        var service = CreateViewService(CreateChannel(-100111, isActive: true), controlService);

        var result = await service.CheckAccess(new PostingChannelIdentification(1));

        result.Status.ShouldBe(nameof(ChannelAccessStatus.NoPostingRights));
        result.Reason.ShouldBe("нет права");
    }

    private static PostingChannelViewService CreateViewService(PostingChannelInfo? channel, IChannelControlService? controlService) =>
        new(
            new FakeTelegramBotChatsService(),
            new FakePostingChannelRepository(channel),
            unitOfWork: null!, // CheckAccess не трогает UnitOfWork
            new FakeChannelControlServiceFactory(controlService));

    private sealed class FakeTelegramBotChatsService : ITelegramBotChatsService
    {
        public Task<TelegramBotChatsResult> GetBotChats(CancellationToken cancellationToken)
            => Task.FromResult(TelegramBotChatsResult.Disabled);

        public Task<ChannelAccess> CheckChannelAccess(TelegramChatId chatId, CancellationToken cancellationToken)
            => Task.FromResult(ChannelAccess.HasAccess);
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
        public Task<ChannelAccess> CheckAccess(CancellationToken cancellationToken) => Task.FromResult(access);
    }

    private static PostingChannelInfo CreateChannel(long chatId, bool isActive) =>
        new(
            new PostingChannelIdentification(1),
            "Существующий",
            BoundProjectId: null,
            new TelegramChannelSettings(new TelegramChatId(chatId)),
            isActive);
}
