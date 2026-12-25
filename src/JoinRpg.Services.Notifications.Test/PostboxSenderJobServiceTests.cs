using JoinRpg.Common.Postbox;
using JoinRpg.DomainTypes.Interfaces;
using JoinRpg.DomainTypes.Notifications;
using JoinRpg.DomainTypes.Users;
using JoinRpg.Interfaces;
using JoinRpg.Interfaces.Notifications;
using JoinRpg.Services.Notifications.Senders;
using JoinRpg.Services.Notifications.Senders.PostboxEmail;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace JoinRpg.Services.Notifications.Test;

// Внутри namespace: снаружи алиас перекрыло бы пространство имён JoinRpg.Services.Email.
using Email = JoinRpg.Common.PrimitiveTypes.Email;

public class PostboxSenderJobServiceTests
{
    private static readonly UserInfoExtended Initiator = new(
        new UserIdentification(1),
        new UserSocialNetworks(null, null, null, null, ContactsAccessType.OnlyForMasters),
        [],
        [],
        [],
        IsAdmin: false,
        SelectedAvatar: null,
        new Email("master@example.com"),
        EmailConfirmed: true,
        new UserFullName(new PrefferedName("Master"), null, null, null),
        VerifiedProfileFlag: false,
        PhoneNumber: null,
        HasPassword: false);

    [Fact]
    public async Task SendAsync_SendsFromServiceAccountWithReplyToInitiator()
    {
        var postbox = new FakePostboxSender(SendingResult.PermanentUserFailure());
        ISenderJob service = new PostboxSenderJobService(
            Options.Create(new PostboxOptions()),
            postbox,
            NullLogger<PostboxSenderJobService>.Instance,
            FakeUserRepository.WithUsers(Initiator),
            Options.Create(new NotificationsOptions { ServiceAccountEmail = "support@example.com" }),
            new NullEntityLinkRenderer());
        var message = new TargetedNotificationMessageForRecipient(
            new NotificationMessageForRecipient(
                new MarkdownString("Тело"),
                new UserIdentification(1),
                "Заголовок",
                new UserIdentification(2),
                EntityReference: null,
                DateTimeOffset.UtcNow,
                SkipSignature: false),
            new NotificationAddress(new Email("player@example.com")),
            Attempts: 0,
            new NotificationId(1));

        var result = await service.SendAsync(message, CancellationToken.None);

        result.ShouldBe(SendingResult.PermanentUserFailure());
        var sent = postbox.Message.ShouldNotBeNull();
        sent.To.ShouldBe(new Email("player@example.com"));
        sent.From.ShouldBe(new PostboxAddress("Master", new Email("support@example.com")));
        sent.ReplyTo.ShouldBe(new PostboxAddress("Master", new Email("master@example.com")));
        sent.Subject.ShouldBe("Заголовок");
        sent.Text.ShouldNotContain("<p>");
        sent.Html.ShouldContain("<p>Тело</p>");
    }

    private sealed class FakePostboxSender(SendingResult result) : IPostboxSender
    {
        public PostboxMessage? Message { get; private set; }

        public Task<SendingResult> SendAsync(PostboxMessage message, CancellationToken cancellationToken)
        {
            Message = message;
            return Task.FromResult(result);
        }
    }

    private sealed class NullEntityLinkRenderer : INotificationEntityLinkRenderer
    {
        public RenderedEntityLink? RenderEntityLink(IProjectEntityId? entityReference) => null;
    }
}
