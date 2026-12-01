using JoinRpg.Common.Telegram;
using JoinRpg.DomainTypes.Posting;
using JoinRpg.Services.Impl.Posting;
using JoinRpg.Services.Impl.Telegram;

namespace JoinRpg.Services.Impl.Test.Posting;

public class ChannelControlServiceFactoryTest
{
    [Fact]
    public void Create_TelegramSettings_ReturnsTelegramControlService()
    {
        var factory = new ChannelControlServiceFactory(new FakeTelegramServiceFactory());

        var service = factory.Create(new TelegramChannelSettings(new TelegramChatId(-100111)));

        _ = service.ShouldBeOfType<TelegramChannelControlService>();
    }

    [Fact]
    public void Create_ZeroChatId_ReturnsNull()
    {
        var factory = new ChannelControlServiceFactory(new FakeTelegramServiceFactory());

        var service = factory.Create(new TelegramChannelSettings(new TelegramChatId(0)));

        service.ShouldBeNull();
    }

    private sealed class FakeTelegramServiceFactory : ITelegramServiceFactory
    {
        private readonly FakeTelegramChatService chats = new();

        public ITelegramSender GetSender(string? botKey = null) => throw new NotSupportedException();

        public ITelegramBotInfoProvider GetBotInfo(string? botKey = null) => throw new NotSupportedException();

        public ITelegramChatService GetChats(string? botKey = null) => chats;
    }

    private sealed class FakeTelegramChatService : ITelegramChatService
    {
        public Task<TelegramRecentChatsResult> GetRecentChatsAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<TelegramRecentChatsResult>(new TelegramRecentChatsDisabled());

        public Task<TelegramChatAccessResult> CheckAccessAsync(
            TelegramChatId chatId,
            CancellationToken cancellationToken = default)
            => Task.FromResult<TelegramChatAccessResult>(new TelegramChatAccessDisabled());
    }
}
