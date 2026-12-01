using JoinRpg.Common.Telegram;
using JoinRpg.Services.Impl.Telegram;
using JoinRpg.Services.Interfaces.Notification;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace JoinRpg.Services.Impl.Test.Telegram;

#pragma warning disable CS0618 // Тест регистрации временных адаптеров до их удаления в следующей итерации
public class TelegramAdapterRegistrationTest
{
    [Fact]
    public void AddJoinRpgTelegramAdapters_ResolvesLegacyServices()
    {
        var services = new ServiceCollection()
            .AddSingleton<ITelegramServiceFactory>(new FakeTelegramServiceFactory())
            .AddSingleton<ITelegramHtmlPreparer>(new FakeTelegramHtmlPreparer())
            .AddSingleton(Options.Create(new TelegramLoginOptions
            {
                BotName = "testbot",
                BotId = 123,
                BotSecret = "secret",
            }))
            .AddJoinRpgTelegramAdapters();
        using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<ITelegramNotificationServiceFactory>()
            .ShouldBeOfType<TelegramNotificationServiceFactoryAdapter>();
        provider.GetRequiredService<ITelegramNotificationService>()
            .ShouldBeOfType<TelegramNotificationServiceAdapter>();
        provider.GetRequiredService<ITelegramBotChatsService>()
            .ShouldBeOfType<TelegramBotChatsServiceAdapter>();
    }

    private sealed class FakeTelegramServiceFactory : ITelegramServiceFactory
    {
        private readonly ITelegramSender sender = new FakeTelegramSender();
        private readonly ITelegramBotInfoProvider botInfo = new FakeTelegramBotInfoProvider();
        private readonly ITelegramChatService chats = new FakeTelegramChatService();

        public ITelegramSender GetSender(string? botKey = null) => sender;

        public ITelegramBotInfoProvider GetBotInfo(string? botKey = null) => botInfo;

        public ITelegramChatService GetChats(string? botKey = null) => chats;
    }

    private sealed class FakeTelegramSender : ITelegramSender
    {
        public Task<TelegramSendResult> SendAsync(
            TelegramOutgoingMessage message,
            CancellationToken cancellationToken = default)
            => Task.FromResult<TelegramSendResult>(new TelegramSendDisabled());
    }

    private sealed class FakeTelegramBotInfoProvider : ITelegramBotInfoProvider
    {
        public Task<TelegramBotInfoResult> GetMeAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<TelegramBotInfoResult>(new TelegramBotInfoDisabled());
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

    private sealed class FakeTelegramHtmlPreparer : ITelegramHtmlPreparer
    {
        public TelegramHtmlString Prepare(string html) => new(html);
    }
}
#pragma warning restore CS0618
