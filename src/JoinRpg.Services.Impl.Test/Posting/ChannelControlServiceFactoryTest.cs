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
        private readonly FakeTelegramBotInfoProvider botInfo = new();

        public ITelegramSender GetSender(TelegramBotKey? botKey = null) => throw new NotSupportedException();

        public ITelegramBotInfoProvider GetBotInfo(TelegramBotKey? botKey = null) => botInfo;
    }

    private sealed class FakeTelegramBotInfoProvider : ITelegramBotInfoProvider
    {
        public Task<TelegramBotInfoResult> GetMeAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<TelegramBotInfoResult>(new TelegramBotInfoDisabled());

        public Task<TelegramRecentChatsResult> GetRecentChatsAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<TelegramRecentChatsResult>(new TelegramRecentChatsDisabled());

        public Task<TelegramChatAccessResult> CheckAccessAsync(
            TelegramChatId chatId,
            CancellationToken cancellationToken = default)
            => Task.FromResult<TelegramChatAccessResult>(new TelegramChatAccessDisabled());

        public Task<TelegramChatInfoResult> GetChatAsync(TelegramChatId chatId, CancellationToken cancellationToken = default)
            => Task.FromResult<TelegramChatInfoResult>(new TelegramChatInfoDisabled());

        public Task<TelegramChatInfoResult> GetChatAsync(string username, CancellationToken cancellationToken = default)
            => Task.FromResult<TelegramChatInfoResult>(new TelegramChatInfoDisabled());
    }
}
