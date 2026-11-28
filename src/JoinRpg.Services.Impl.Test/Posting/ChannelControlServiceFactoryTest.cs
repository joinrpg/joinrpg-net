using JoinRpg.DomainTypes.Posting;
using JoinRpg.Services.Impl.Posting;
using JoinRpg.Services.Interfaces.Notification;
using JoinRpg.Services.Interfaces.Posting;

namespace JoinRpg.Services.Impl.Test.Posting;

public class ChannelControlServiceFactoryTest
{
    [Fact]
    public void Create_TelegramSettings_ReturnsTelegramControlService()
    {
        var factory = new ChannelControlServiceFactory(new FakeTelegramBotChatsService());

        var service = factory.Create(new TelegramChannelSettings(new TelegramChatId(-100111)));

        _ = service.ShouldBeOfType<JoinRpg.Common.Telegram.TelegramChannelControlService>();
    }

    [Fact]
    public void Create_ZeroChatId_ReturnsNull()
    {
        var factory = new ChannelControlServiceFactory(new FakeTelegramBotChatsService());

        var service = factory.Create(new TelegramChannelSettings(new TelegramChatId(0)));

        service.ShouldBeNull();
    }

    private sealed class FakeTelegramBotChatsService : ITelegramBotChatsService
    {
        public Task<TelegramBotChatsResult> GetBotChats(CancellationToken cancellationToken)
            => Task.FromResult(TelegramBotChatsResult.Disabled);

        public Task<ChannelAccess> CheckChannelAccess(TelegramChatId chatId, CancellationToken cancellationToken)
            => Task.FromResult(ChannelAccess.HasAccess);
    }
}
