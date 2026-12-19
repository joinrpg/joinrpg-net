using JoinRpg.Common.Telegram;
using JoinRpg.Services.Impl.Telegram;
using JoinRpg.Services.Interfaces.Posting;

namespace JoinRpg.Services.Impl.Test.Telegram;

public class TelegramChannelControlServiceTest
{
    private static readonly TelegramChatId ChatId = new(-100123);

    [Theory]
    [InlineData(TelegramChatAccessStatus.Allowed, ChannelAccessStatus.HasAccess)]
    [InlineData(TelegramChatAccessStatus.NotMember, ChannelAccessStatus.NotMember)]
    [InlineData(TelegramChatAccessStatus.NoPostingRights, ChannelAccessStatus.NoPostingRights)]
    [InlineData(TelegramChatAccessStatus.Unknown, ChannelAccessStatus.Unknown)]
    public async Task CheckAccess_Success_MapsAllStatuses(
        TelegramChatAccessStatus telegramStatus,
        ChannelAccessStatus expectedStatus)
    {
        var chats = new FakeTelegramBotInfoProvider(new TelegramChatAccessSucceeded(telegramStatus));
        var service = new TelegramChannelControlService(ChatId, chats);

        var result = await service.CheckAccess(CancellationToken.None);

        result.Status.ShouldBe(expectedStatus);
        chats.ChatId.ShouldBe(ChatId);
    }

    [Fact]
    public async Task CheckAccess_Disabled_MapsToUnknownNotSuccess()
    {
        var chats = new FakeTelegramBotInfoProvider(new TelegramChatAccessDisabled());
        var service = new TelegramChannelControlService(ChatId, chats);

        var result = await service.CheckAccess(CancellationToken.None);

        result.Status.ShouldBe(ChannelAccessStatus.Unknown);
        result.Status.ShouldNotBe(ChannelAccessStatus.HasAccess);
    }

    [Fact]
    public async Task CheckAccess_Failure_MapsToUnknownWithDescription()
    {
        var chats = new FakeTelegramBotInfoProvider(new TelegramChatAccessFailed(
            new TelegramError(TelegramErrorKind.TemporaryUnavailable, 500, null, "Server unavailable", null)));
        var service = new TelegramChannelControlService(ChatId, chats);

        var result = await service.CheckAccess(CancellationToken.None);

        result.Status.ShouldBe(ChannelAccessStatus.Unknown);
        result.Reason.ShouldBe("Server unavailable");
    }

    private sealed class FakeTelegramBotInfoProvider(TelegramChatAccessResult result) : ITelegramBotInfoProvider
    {
        public TelegramChatId? ChatId { get; private set; }

        public Task<TelegramBotInfoResult> GetMeAsync(CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<TelegramRecentChatsResult> GetRecentChatsAsync(CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<TelegramChatAccessResult> CheckAccessAsync(
            TelegramChatId chatId,
            CancellationToken cancellationToken = default)
        {
            ChatId = chatId;
            return Task.FromResult(result);
        }

        public Task<TelegramChatInfoResult> GetChatAsync(TelegramChatId chatId, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<TelegramChatInfoResult> GetChatAsync(string username, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }
}
