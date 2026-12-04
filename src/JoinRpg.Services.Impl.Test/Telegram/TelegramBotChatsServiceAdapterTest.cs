using JoinRpg.Common.Telegram;
using JoinRpg.Services.Impl.Telegram;
using JoinRpg.Services.Interfaces.Notification;
using Microsoft.Extensions.Options;
using LegacyTelegramBotChat = JoinRpg.Services.Interfaces.Notification.TelegramBotChat;
using NeutralTelegramBotChat = JoinRpg.Common.Telegram.TelegramBotChat;

namespace JoinRpg.Services.Impl.Test.Telegram;

#pragma warning disable CS0618 // Тесты временного адаптера до его удаления в следующей итерации
public class TelegramBotChatsServiceAdapterTest
{
    [Fact]
    public async Task GetBotChats_Success_MapsBotNameAndChats()
    {
        var chats = new FakeTelegramBotInfoProvider(new TelegramRecentChatsSucceeded([
            new NeutralTelegramBotChat(new TelegramChatId(-100), "Channel", TelegramChatKind.Channel),
            new NeutralTelegramBotChat(new TelegramChatId(-200), "Group", TelegramChatKind.Group),
        ]));
        var service = CreateService(chats);

        var result = await service.GetBotChats(CancellationToken.None);

        result.Enabled.ShouldBeTrue();
        result.BotName.ShouldBe("testbot");
        result.Chats.ShouldBe([
            new LegacyTelegramBotChat(new TelegramChatId(-100), "Channel"),
            new LegacyTelegramBotChat(new TelegramChatId(-200), "Group"),
        ]);
    }

    [Fact]
    public async Task GetBotChats_Disabled_MapsToDisabledEvenWhenBotNameExists()
    {
        var chats = new FakeTelegramBotInfoProvider(new TelegramRecentChatsDisabled());
        var service = CreateService(chats);

        var result = await service.GetBotChats(CancellationToken.None);

        result.ShouldBe(TelegramBotChatsResult.Disabled);
        result.Enabled.ShouldBeFalse();
    }

    [Fact]
    public async Task GetBotChats_Failure_ThrowsWithTelegramDescription()
    {
        var chats = new FakeTelegramBotInfoProvider(new TelegramRecentChatsFailed(
            new TelegramError(TelegramErrorKind.AuthenticationFailed, 401, 401, "Unauthorized", null)));
        var service = CreateService(chats);

        var exception = await Should.ThrowAsync<InvalidOperationException>(
            () => service.GetBotChats(CancellationToken.None));

        exception.Message.ShouldContain("Unauthorized");
    }

    [Fact]
    public async Task GetBotChats_PassesCanceledTokenToChatService()
    {
        var chats = new FakeTelegramBotInfoProvider(new TelegramRecentChatsDisabled());
        var service = CreateService(chats);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        _ = await service.GetBotChats(cancellation.Token);

        chats.CancellationToken.ShouldBe(cancellation.Token);
    }

    private static TelegramBotChatsServiceAdapter CreateService(ITelegramBotInfoProvider chats)
        => new(
            new FakeTelegramServiceFactory(chats),
            Options.Create(new TelegramLoginOptions
            {
                BotName = "testbot",
                BotId = 123,
                BotSecret = "secret",
            }));

    private sealed class FakeTelegramBotInfoProvider(TelegramRecentChatsResult result) : ITelegramBotInfoProvider
    {
        public CancellationToken CancellationToken { get; private set; }

        public Task<TelegramBotInfoResult> GetMeAsync(CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<TelegramRecentChatsResult> GetRecentChatsAsync(CancellationToken cancellationToken = default)
        {
            CancellationToken = cancellationToken;
            return Task.FromResult(result);
        }

        public Task<TelegramChatAccessResult> CheckAccessAsync(
            TelegramChatId chatId,
            CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }

    private sealed class FakeTelegramServiceFactory(ITelegramBotInfoProvider botInfo) : ITelegramServiceFactory
    {
        public ITelegramSender GetSender(string? botKey = null) => throw new NotSupportedException();

        public ITelegramBotInfoProvider GetBotInfo(string? botKey = null) => botInfo;
    }
}
#pragma warning restore CS0618
