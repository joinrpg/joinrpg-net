using JoinRpg.Common.Telegram;
using JoinRpg.Services.Impl.Telegram;

namespace JoinRpg.Services.Impl.Test.Telegram;

#pragma warning disable CS0618 // Тесты временного адаптера до его удаления в следующей итерации
public class TelegramNotificationServiceAdapterTest
{
    private static readonly TelegramChatId ChatId = new(123);
    private static readonly TelegramHtmlString Contents = new("<b>raw</b>");

    [Fact]
    public async Task SendTelegramNotification_Success_MapsToSuccess()
    {
        var sender = new FakeTelegramSender(new TelegramSendSucceeded(456));
        var service = CreateService(sender);

        var result = await service.SendTelegramNotification(ChatId, Contents);

        result.ShouldBe(SendingResult.Success());
    }

    [Fact]
    public async Task SendTelegramNotification_Disabled_MapsToSkipped()
    {
        var sender = new FakeTelegramSender(new TelegramSendDisabled());
        var service = CreateService(sender);

        var result = await service.SendTelegramNotification(ChatId, Contents);

        result.ShouldBe(SendingResult.Skipped());
        result.Succeeded.ShouldBeFalse();
    }

    [Theory]
    [InlineData(TelegramErrorKind.RecipientBlocked)]
    [InlineData(TelegramErrorKind.ChatNotFound)]
    [InlineData(TelegramErrorKind.Forbidden)]
    [InlineData(TelegramErrorKind.InvalidMessage)]
    public async Task SendTelegramNotification_RecipientOrMessageError_MapsToPermanentUserFailure(TelegramErrorKind kind)
    {
        var sender = new FakeTelegramSender(Failure(kind));
        var service = CreateService(sender);

        var result = await service.SendTelegramNotification(ChatId, Contents);

        result.ShouldBe(SendingResult.PermanentUserFailure());
    }

    [Theory]
    [InlineData(TelegramErrorKind.RateLimited, 17)]
    [InlineData(TelegramErrorKind.TemporaryUnavailable, 5)]
    public async Task SendTelegramNotification_RetryableError_MapsToCommonFailureWithRetryAfter(
        TelegramErrorKind kind,
        int retryAfterSeconds)
    {
        var retryAfter = TimeSpan.FromSeconds(retryAfterSeconds);
        var sender = new FakeTelegramSender(Failure(kind, retryAfter));
        var service = CreateService(sender);

        var result = await service.SendTelegramNotification(ChatId, Contents);

        result.ShouldBe(SendingResult.CommonFailure() with { RetryAfter = retryAfter });
    }

    [Theory]
    [InlineData(TelegramErrorKind.AuthenticationFailed)]
    [InlineData(TelegramErrorKind.Unknown)]
    public async Task SendTelegramNotification_CommonError_MapsToCommonFailure(TelegramErrorKind kind)
    {
        var sender = new FakeTelegramSender(Failure(kind));
        var service = CreateService(sender);

        var result = await service.SendTelegramNotification(ChatId, Contents);

        result.ShouldBe(SendingResult.CommonFailure());
    }

    [Fact]
    public async Task SendTelegramNotification_PreparesHtmlAndPreservesMessageOptions()
    {
        var sender = new FakeTelegramSender(new TelegramSendSucceeded(456));
        var preparer = new FakeTelegramHtmlPreparer(new TelegramHtmlString("prepared"));
        var service = CreateService(sender, preparer);

        _ = await service.SendTelegramNotification(ChatId, Contents);

        preparer.Input.ShouldBe(Contents.Contents);
        var message = sender.Message.ShouldNotBeNull();
        message.ChatId.ShouldBe(ChatId);
        message.Text.ShouldBe("prepared");
        message.Format.ShouldBe(TelegramTextFormat.Html);
        message.DisableLinkPreview.ShouldBeTrue();
    }

    [Fact]
    public async Task GetMyUserName_Success_ReturnsUsername()
    {
        var botInfo = new FakeTelegramBotInfoProvider(
            new TelegramBotInfoSucceeded(new TelegramBotInfo(1, "joinrpg_bot")));
        var service = CreateService(botInfo: botInfo);

        var result = await service.GetMyUserName(CancellationToken.None);

        result.ShouldBe("joinrpg_bot");
    }

    [Fact]
    public async Task GetMyUserName_Disabled_ReturnsNull()
    {
        var botInfo = new FakeTelegramBotInfoProvider(new TelegramBotInfoDisabled());
        var service = CreateService(botInfo: botInfo);

        var result = await service.GetMyUserName(CancellationToken.None);

        result.ShouldBeNull();
    }

    [Fact]
    public async Task GetMyUserName_PassesCanceledTokenToBotInfo()
    {
        var botInfo = new FakeTelegramBotInfoProvider(new TelegramBotInfoDisabled());
        var service = CreateService(botInfo: botInfo);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        _ = await service.GetMyUserName(cancellation.Token);

        botInfo.CancellationToken.ShouldBe(cancellation.Token);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void FactoryAdapter_WithDefaultBotKey_PassesKeyToBothServices(string? botKey)
    {
        var factory = new FakeTelegramServiceFactory();
        var adapter = new TelegramNotificationServiceFactoryAdapter(factory, new FakeTelegramHtmlPreparer(Contents));

        _ = adapter.GetService(botKey).ShouldBeOfType<TelegramNotificationServiceAdapter>();

        factory.SenderKeys.ShouldBe([botKey]);
        factory.BotInfoKeys.ShouldBe([botKey]);
    }

    [Fact]
    public void FactoryAdapter_WithOtherBotKey_PassesKeyToBothServices()
    {
        var factory = new FakeTelegramServiceFactory();
        var adapter = new TelegramNotificationServiceFactoryAdapter(factory, new FakeTelegramHtmlPreparer(Contents));

        _ = adapter.GetService("other").ShouldBeOfType<TelegramNotificationServiceAdapter>();

        factory.SenderKeys.ShouldBe(["other"]);
        factory.BotInfoKeys.ShouldBe(["other"]);
    }

    [Fact]
    public void FactoryAdapter_WithMismatchedBotKey_PropagatesArgumentException()
    {
        var factory = new FakeTelegramServiceFactory
        {
            GetSenderException = new ArgumentException("Unknown bot", "botKey"),
        };
        var adapter = new TelegramNotificationServiceFactoryAdapter(factory, new FakeTelegramHtmlPreparer(Contents));

        var exception = Should.Throw<ArgumentException>(() => adapter.GetService("other"));

        exception.ShouldBeSameAs(factory.GetSenderException);
        factory.BotInfoKeys.ShouldBeEmpty();
    }

    private static TelegramNotificationServiceAdapter CreateService(
        FakeTelegramSender? sender = null,
        FakeTelegramHtmlPreparer? preparer = null,
        FakeTelegramBotInfoProvider? botInfo = null)
        => new(
            sender ?? new FakeTelegramSender(new TelegramSendSucceeded(456)),
            botInfo ?? new FakeTelegramBotInfoProvider(new TelegramBotInfoDisabled()),
            preparer ?? new FakeTelegramHtmlPreparer(Contents));

    private static TelegramSendFailed Failure(TelegramErrorKind kind, TimeSpan? retryAfter = null)
        => new(new TelegramError(kind, null, null, "Telegram failed", retryAfter));

    private sealed class FakeTelegramSender(TelegramSendResult result) : ITelegramSender
    {
        public TelegramOutgoingMessage? Message { get; private set; }

        public Task<TelegramSendResult> SendAsync(
            TelegramOutgoingMessage message,
            CancellationToken cancellationToken = default)
        {
            Message = message;
            return Task.FromResult(result);
        }
    }

    private sealed class FakeTelegramBotInfoProvider(TelegramBotInfoResult result) : ITelegramBotInfoProvider
    {
        public CancellationToken CancellationToken { get; private set; }

        public Task<TelegramBotInfoResult> GetMeAsync(CancellationToken cancellationToken = default)
        {
            CancellationToken = cancellationToken;
            return Task.FromResult(result);
        }

        public Task<TelegramRecentChatsResult> GetRecentChatsAsync(CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<TelegramChatAccessResult> CheckAccessAsync(
            TelegramChatId chatId,
            CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }

    private sealed class FakeTelegramHtmlPreparer(TelegramHtmlString result) : ITelegramHtmlPreparer
    {
        public string? Input { get; private set; }

        public TelegramHtmlString Prepare(string html)
        {
            Input = html;
            return result;
        }
    }

    private sealed class FakeTelegramServiceFactory : ITelegramServiceFactory
    {
        private readonly FakeTelegramSender sender = new(new TelegramSendSucceeded(456));
        private readonly FakeTelegramBotInfoProvider botInfo = new(new TelegramBotInfoDisabled());

        public List<string?> SenderKeys { get; } = [];
        public List<string?> BotInfoKeys { get; } = [];
        public ArgumentException? GetSenderException { get; init; }

        public ITelegramSender GetSender(string? botKey = null)
        {
            SenderKeys.Add(botKey);
            if (GetSenderException is not null)
            {
                throw GetSenderException;
            }
            return sender;
        }

        public ITelegramBotInfoProvider GetBotInfo(string? botKey = null)
        {
            BotInfoKeys.Add(botKey);
            return botInfo;
        }
    }
}
#pragma warning restore CS0618
