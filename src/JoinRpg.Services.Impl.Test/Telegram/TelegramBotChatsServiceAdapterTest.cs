using JoinRpg.Common.Telegram;
using JoinRpg.Services.Impl.Telegram;
using JoinRpg.Services.Interfaces.Notification;
using Microsoft.Extensions.Options;
using LegacyTelegramBotChat = JoinRpg.Services.Interfaces.Notification.TelegramBotChat;
using NeutralTelegramBotChat = JoinRpg.Common.Telegram.TelegramBotChat;

namespace JoinRpg.Services.Impl.Test.Telegram;

public class TelegramBotChatsServiceAdapterTest
{
    [Fact]
    public async Task GetBotChats_Success_MapsBotNameAndChats()
    {
        var chats = new FakeTelegramChatService(new TelegramRecentChatsSucceeded([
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
        var chats = new FakeTelegramChatService(new TelegramRecentChatsDisabled());
        var service = CreateService(chats);

        var result = await service.GetBotChats(CancellationToken.None);

        result.ShouldBe(TelegramBotChatsResult.Disabled);
        result.Enabled.ShouldBeFalse();
    }

    [Fact]
    public async Task GetBotChats_Failure_ThrowsWithTelegramDescription()
    {
        var chats = new FakeTelegramChatService(new TelegramRecentChatsFailed(
            new TelegramError(TelegramErrorKind.AuthenticationFailed, 401, 401, "Unauthorized", null)));
        var service = CreateService(chats);

        var exception = await Should.ThrowAsync<InvalidOperationException>(
            () => service.GetBotChats(CancellationToken.None));

        exception.Message.ShouldContain("Unauthorized");
    }

    private static TelegramBotChatsServiceAdapter CreateService(ITelegramChatService chats)
        => new(
            new FakeTelegramServiceFactory(chats),
            Options.Create(new TelegramLoginOptions
            {
                BotName = "testbot",
                BotId = 123,
                BotSecret = "secret",
            }));

    private sealed class FakeTelegramChatService(TelegramRecentChatsResult result) : ITelegramChatService
    {
        public Task<TelegramRecentChatsResult> GetRecentChatsAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(result);

        public Task<TelegramChatAccessResult> CheckAccessAsync(
            TelegramChatId chatId,
            CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }

    private sealed class FakeTelegramServiceFactory(ITelegramChatService chats) : ITelegramServiceFactory
    {
        public ITelegramSender GetSender(string? botKey = null) => throw new NotSupportedException();

        public ITelegramBotInfoProvider GetBotInfo(string? botKey = null) => throw new NotSupportedException();

        public ITelegramChatService GetChats(string? botKey = null) => chats;
    }
}
