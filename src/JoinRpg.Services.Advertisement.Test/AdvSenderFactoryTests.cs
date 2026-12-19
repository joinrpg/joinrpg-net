using JoinRpg.Common.Telegram;

namespace JoinRpg.Services.Advertisement.Test;

public class AdvSenderFactoryTests
{
    private static AdvSenderFactory CreateFactory(
        FakeTelegramServiceFactory? telegramServiceFactory = null,
        FakeTelegramHtmlPreparer? htmlPreparer = null) =>
        new(
            telegramServiceFactory ?? new FakeTelegramServiceFactory(),
            htmlPreparer ?? new FakeTelegramHtmlPreparer(),
            Options.Create(new KogdaIgraOptions { HostName = new Uri("https://kogda-igra.ru") }),
            new FakeProjectUriLocator());

    [Fact]
    public void Create_TelegramSettingsWithChatId_ReturnsSender()
    {
        var factory = CreateFactory();
        var channel = new PostingChannelInfo(
            new PostingChannelIdentification(1), Name: "Test", BoundProjectId: null, new TelegramChannelSettings(new TelegramChatId(-100)));

        var sender = factory.Create(channel);

        sender.ShouldNotBeNull();
        sender.ShouldBeOfType<TelegramSingleHotRoleSender>();
    }

    [Fact]
    public void Create_TelegramSettingsWithZeroChatId_ReturnsNull()
    {
        var factory = CreateFactory();
        var channel = new PostingChannelInfo(
            new PostingChannelIdentification(1), Name: "Test", BoundProjectId: null, new TelegramChannelSettings(new TelegramChatId(0)));

        factory.Create(channel).ShouldBeNull();
    }

    [Fact]
    public void CreateNewlyOpenedProjectsDigestSender_TelegramSettingsWithChatId_ReturnsSender()
    {
        var factory = CreateFactory();
        var channel = new PostingChannelInfo(
            new PostingChannelIdentification(1), Name: "Test", BoundProjectId: null, new TelegramChannelSettings(new TelegramChatId(-100)));

        var sender = factory.CreateNewlyOpenedProjectsDigestSender(channel);

        sender.ShouldNotBeNull();
        sender.ShouldBeOfType<TelegramNewlyOpenedProjectsDigestSender>();
    }

    [Fact]
    public void CreateNewlyOpenedProjectsDigestSender_TelegramSettingsWithZeroChatId_ReturnsNull()
    {
        var factory = CreateFactory();
        var channel = new PostingChannelInfo(
            new PostingChannelIdentification(1), Name: "Test", BoundProjectId: null, new TelegramChannelSettings(new TelegramChatId(0)));

        factory.CreateNewlyOpenedProjectsDigestSender(channel).ShouldBeNull();
    }

    [Fact]
    public async Task DigestSender_PreparesFinalHtmlAndUsesDefaultBot()
    {
        var telegramServiceFactory = new FakeTelegramServiceFactory();
        var htmlPreparer = new FakeTelegramHtmlPreparer(new TelegramHtmlString("prepared"));
        var factory = CreateFactory(telegramServiceFactory, htmlPreparer);
        var sender = factory.CreateNewlyOpenedProjectsDigestSender(CreateTelegramChannel());

        var result = await sender!.Send([]);

        result.Succeeded.ShouldBeTrue();
        htmlPreparer.Input.ShouldBe(
            "<strong>На прошлой неделе открылись заявки:</strong>\n\n\n\n" +
            "<em>Бот JoinRpg (<a href=\"https://docs.joinrpg.ru/call_to_larp/\">что это/как попасть</a>?)</em>");
        telegramServiceFactory.LastSenderKey.ShouldBeNull();
        telegramServiceFactory.Sender.Message!.Target.ShouldBe(new TelegramSendTarget(new TelegramChatId(-100)));
        telegramServiceFactory.Sender.Message.Text.ShouldBe("prepared");
        telegramServiceFactory.Sender.Message.Format.ShouldBe(TelegramTextFormat.Html);
    }

    [Fact]
    public async Task DigestSender_ChannelWithThread_SendsToThread()
    {
        var telegramServiceFactory = new FakeTelegramServiceFactory();
        var channel = new PostingChannelInfo(new PostingChannelIdentification(1), Name: "Test", BoundProjectId: null,
            new TelegramChannelSettings(new TelegramChatId(-100), new TelegramMessageThreadId(42)));
        var sender = CreateFactory(telegramServiceFactory).CreateNewlyOpenedProjectsDigestSender(channel);

        _ = await sender!.Send([]);

        telegramServiceFactory.Sender.Message!.Target.ShouldBe(
            new TelegramSendTarget(new TelegramChatId(-100), new TelegramMessageThreadId(42)));
    }

    [Fact]
    public async Task DigestSender_Disabled_MapsToSkipped()
    {
        var telegramServiceFactory = new FakeTelegramServiceFactory(new TelegramSendDisabled());
        var sender = CreateFactory(telegramServiceFactory).CreateNewlyOpenedProjectsDigestSender(CreateTelegramChannel());

        var result = await sender!.Send([]);

        result.ShouldBe(SendingResult.Skipped());
        result.Succeeded.ShouldBeFalse();
    }

    [Fact]
    public async Task DigestSender_RateLimited_MapsToCommonFailureWithRetryAfter()
    {
        var retryAfter = TimeSpan.FromSeconds(17);
        var telegramServiceFactory = new FakeTelegramServiceFactory(new TelegramSendFailed(
            new TelegramError(TelegramErrorKind.RateLimited, 429, 429, "Too Many Requests", retryAfter)));
        var sender = CreateFactory(telegramServiceFactory).CreateNewlyOpenedProjectsDigestSender(CreateTelegramChannel());

        var result = await sender!.Send([]);

        result.ShouldBe(SendingResult.CommonFailure() with { RetryAfter = retryAfter });
    }

    private static PostingChannelInfo CreateTelegramChannel() =>
        new(new PostingChannelIdentification(1), Name: "Test", BoundProjectId: null,
            new TelegramChannelSettings(new TelegramChatId(-100)));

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

    private sealed class FakeTelegramServiceFactory(TelegramSendResult? result = null) : ITelegramServiceFactory
    {
        public FakeTelegramSender Sender { get; } = new(result ?? new TelegramSendSucceeded(456));
        public TelegramBotKey? LastSenderKey { get; private set; } = "not called";

        public ITelegramSender GetSender(TelegramBotKey? botKey = null)
        {
            LastSenderKey = botKey;
            return Sender;
        }

        public ITelegramBotInfoProvider GetBotInfo(TelegramBotKey? botKey = null) => throw new NotSupportedException();
    }

    private sealed class FakeTelegramHtmlPreparer(TelegramHtmlString? result = null) : ITelegramHtmlPreparer
    {
        public string? Input { get; private set; }

        public TelegramHtmlString Prepare(string html)
        {
            Input = html;
            return result ?? new TelegramHtmlString(html);
        }
    }

    private sealed class FakeProjectUriLocator : IUriLocator<ProjectIdentification>
    {
        public Uri GetUri(ProjectIdentification target) => new($"https://joinrpg.ru/{target.Value}/home");
    }
}
