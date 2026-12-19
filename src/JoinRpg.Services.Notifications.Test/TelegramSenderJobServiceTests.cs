using JoinRpg.Common.Telegram;
using JoinRpg.Data.Interfaces;
using JoinRpg.DomainTypes.Interfaces;
using JoinRpg.DomainTypes.Notifications;
using JoinRpg.DomainTypes.Users;
using JoinRpg.Interfaces.Notifications;
using JoinRpg.Services.Interfaces.Notification;
using JoinRpg.Services.Notifications.Senders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace JoinRpg.Services.Notifications.Test;

public class TelegramSenderJobServiceTests
{
    /// <summary>Инициатор уведомления — его отображаемое имя уезжает в подпись.</summary>
    private static readonly UserInfoExtended Initiator = new(
        new UserIdentification(1),
        new UserSocialNetworks(null, null, null, null, ContactsAccessType.OnlyForMasters),
        [],
        [],
        [],
        IsAdmin: true,
        SelectedAvatar: null,
        new JoinRpg.Common.PrimitiveTypes.Email("robot@joinrpg.ru"),
        EmailConfirmed: true,
        new UserFullName(new PrefferedName("Master"), null, null, null),
        VerifiedProfileFlag: false,
        PhoneNumber: null,
        HasPassword: false);

    private static TargetedNotificationMessageForRecipient MakeMessage(bool skipSignature, TelegramChatId chatId) =>
        new(
            new NotificationMessageForRecipient(
                new MarkdownString("Тело"),
                new UserIdentification(1),
                "Заголовок",
                new UserIdentification(1),
                EntityReference: null,
                DateTimeOffset.UtcNow,
                skipSignature),
            new NotificationAddress(chatId),
            Attempts: 0,
            new NotificationId(1));

    [Fact]
    public void Enabled_WithExplicitlyEnabledTransportAndNoLegacyBotName_ReturnsTrue()
    {
        using var provider = CreateProvider(
            new TelegramLoginOptions { BotName = "", BotId = new TelegramChatId(1), BotSecret = "secret" },
            new TelegramBotOptions { Enabled = true, BotId = new TelegramChatId(1), BotSecret = "secret" });

        provider.GetRequiredService<TelegramSenderJobService>().Enabled.ShouldBeTrue();
    }

    [Fact]
    public void Enabled_WithExplicitlyDisabledTransportAndLegacyBotName_ReturnsFalse()
    {
        using var provider = CreateProvider(
            new TelegramLoginOptions { BotName = "legacy-bot", BotId = new TelegramChatId(1), BotSecret = "secret" },
            new TelegramBotOptions { Enabled = false, BotId = new TelegramChatId(1), BotSecret = "secret" });

        provider.GetRequiredService<TelegramSenderJobService>().Enabled.ShouldBeFalse();
    }

    [Fact]
    public void Enabled_WithInferredTransportAndNoLegacyBotName_ReturnsTrue()
    {
        using var provider = CreateProvider(
            new TelegramLoginOptions { BotName = "", BotId = new TelegramChatId(1), BotSecret = "secret" },
            new TelegramBotOptions { BotId = new TelegramChatId(1), BotSecret = "secret" });

        provider.GetRequiredService<TelegramSenderJobService>().Enabled.ShouldBeTrue();
    }

    [Fact]
    public async Task SendAsync_SkipSignature_DoesNotResolveInitiatorDisplayName()
    {
        var sender = new FakeTelegramSender(new TelegramSendSucceeded(456));
        var preparer = new FakeTelegramHtmlPreparer();
        var factory = new FakeTelegramServiceFactory(sender);
        var service = CreateService(
            factory,
            preparer,
            userRepository: FakeUserRepository.MustNotBeCalled("при SkipSignature=true подпись не строится"));

        var chatId = new TelegramChatId(-100);
        var result = await service.SendAsync(MakeMessage(skipSignature: true, chatId), CancellationToken.None);

        result.Succeeded.ShouldBeTrue();
        sender.Message!.Target.ShouldBe(new TelegramSendTarget(chatId));
        preparer.Input.ShouldNotBeNull().ShouldNotContain("<em>");
        factory.LastSenderKey.ShouldBeNull();
    }

    [Fact]
    public async Task SendAsync_PreparesFinalHtmlAfterHeaderBodyLinkAndSignature()
    {
        var sender = new FakeTelegramSender(new TelegramSendSucceeded(456));
        var preparer = new FakeTelegramHtmlPreparer(new TelegramHtmlString("final"));
        var service = CreateService(
            new FakeTelegramServiceFactory(sender),
            preparer,
            userRepository: FakeUserRepository.WithUsers(Initiator),
            linkRenderer: new FixedEntityLinkRenderer());

        _ = await service.SendAsync(MakeMessage(skipSignature: false, new TelegramChatId(-100)), CancellationToken.None);

        preparer.Input.ShouldBe(
            "<strong>Заголовок</strong>\n\n<p>Тело</p>\n\n" +
            "<p><a href=\"https://joinrpg.ru/claim/1\" target=\"_blank\" rel=\"nofollow\">Открыть</a></p>\n\n" +
            "<p><em>Master</em></p>");
        sender.Message!.Text.ShouldBe("final");
        sender.Message.Format.ShouldBe(TelegramTextFormat.Html);
        sender.Message.DisableLinkPreview.ShouldBeTrue();
    }

    [Fact]
    public async Task SendAsync_PassesStoppingTokenToSender()
    {
        var sender = new FakeTelegramSender(new TelegramSendSucceeded(456));
        var service = CreateService(new FakeTelegramServiceFactory(sender), new FakeTelegramHtmlPreparer());
        using var cancellation = new CancellationTokenSource();

        _ = await service.SendAsync(MakeMessage(skipSignature: true, new TelegramChatId(-100)), cancellation.Token);

        sender.CancellationToken.ShouldBe(cancellation.Token);
    }

    [Fact]
    public async Task SendAsync_RateLimited_MapsCommonFailureWithRetryAfter()
    {
        var retryAfter = TimeSpan.FromSeconds(17);
        var sender = new FakeTelegramSender(new TelegramSendFailed(
            new TelegramError(TelegramErrorKind.RateLimited, 429, 429, "Too Many Requests", retryAfter)));
        var service = CreateService(new FakeTelegramServiceFactory(sender), new FakeTelegramHtmlPreparer());

        var result = await service.SendAsync(MakeMessage(skipSignature: true, new TelegramChatId(-100)), CancellationToken.None);

        result.ShouldBe(SendingResult.CommonFailure() with { RetryAfter = retryAfter });
    }

    private static ServiceProvider CreateProvider(
        TelegramLoginOptions legacyOptions,
        TelegramBotOptions transportOptions)
        => new ServiceCollection()
            .AddSingleton(Options.Create(legacyOptions))
            .AddSingleton(Options.Create(transportOptions))
            .AddSingleton<ITelegramServiceFactory>(new FakeTelegramServiceFactory(
                new FakeTelegramSender(new TelegramSendSucceeded(456))))
            .AddSingleton<ITelegramHtmlPreparer>(new FakeTelegramHtmlPreparer())
            .AddSingleton<IUserRepository>(FakeUserRepository.WithUsers(Initiator))
            .AddSingleton<INotificationEntityLinkRenderer>(new NullEntityLinkRenderer())
            .AddTransient<TelegramSenderJobService>()
            .BuildServiceProvider();

    private static TelegramSenderJobService CreateService(
        FakeTelegramServiceFactory factory,
        FakeTelegramHtmlPreparer preparer,
        IUserRepository? userRepository = null,
        INotificationEntityLinkRenderer? linkRenderer = null)
        => new(
            Options.Create(new TelegramBotOptions { BotId = new TelegramChatId(1), BotSecret = "secret" }),
            factory,
            preparer,
            userRepository ?? FakeUserRepository.WithUsers(Initiator),
            linkRenderer ?? new NullEntityLinkRenderer());

    private sealed class FakeTelegramSender(TelegramSendResult result) : ITelegramSender
    {
        public TelegramOutgoingMessage? Message { get; private set; }
        public CancellationToken CancellationToken { get; private set; }

        public Task<TelegramSendResult> SendAsync(
            TelegramOutgoingMessage message,
            CancellationToken cancellationToken = default)
        {
            Message = message;
            CancellationToken = cancellationToken;
            return Task.FromResult(result);
        }
    }

    private sealed class FakeTelegramServiceFactory(FakeTelegramSender sender) : ITelegramServiceFactory
    {
        public TelegramBotKey? LastSenderKey { get; private set; } = "not called";

        public ITelegramSender GetSender(TelegramBotKey? botKey = null)
        {
            LastSenderKey = botKey;
            return sender;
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

    private sealed class NullEntityLinkRenderer : INotificationEntityLinkRenderer
    {
        public RenderedEntityLink? RenderEntityLink(IProjectEntityId? entityReference) => null;
    }

    private sealed class FixedEntityLinkRenderer : INotificationEntityLinkRenderer
    {
        public RenderedEntityLink RenderEntityLink(IProjectEntityId? entityReference)
            => new(new MarkdownString("[Открыть](https://joinrpg.ru/claim/1)"), "https://joinrpg.ru/claim/1");
    }
}
