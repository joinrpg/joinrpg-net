using JoinRpg.Common.Postbox;
using JoinRpg.Data.Interfaces;
using JoinRpg.Interfaces;
using JoinRpg.Markdown;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JoinRpg.Services.Notifications.Senders.PostboxEmail;

internal class PostboxSenderJobService(
    IOptions<PostboxOptions> options,
    IPostboxSender postboxSender,
    ILogger<PostboxSenderJobService> logger,
    IUserRepository userRepository,
    IOptions<NotificationsOptions> notificationOptions,
    INotificationEntityLinkRenderer linkRenderer
    ) : ISenderJob
{
    static NotificationChannel ISenderJob.Channel => NotificationChannel.Email;

    NotificationChannel ISenderJob.InstanceChannel => NotificationChannel.Email;

    bool ISenderJob.Enabled => options.Value.Enabled;

    async Task<SendingResult> ISenderJob.SendAsync(TargetedNotificationMessageForRecipient message, CancellationToken stoppingToken)
    {
        var sender = await userRepository.GetRequiredUserInfoExtended(message.Message.Initiator);
        var entityLink = linkRenderer.RenderEntityLink(message.Message.EntityReference);
        var (text, html) = FormatBody(message.Message.Body, sender.DisplayName, entityLink);

        var email = new PostboxMessage
        {
            To = message.NotificationAddress.AsEmail(),
            From = new PostboxAddress(sender.DisplayName.DisplayName, new Email(notificationOptions.Value.ServiceAccountEmail)),
            ReplyTo = new PostboxAddress(sender.DisplayName.DisplayName, sender.Email),
            Subject = message.Message.Header,
            Text = text,
            Html = html,
        };

        // Пакет не знает номера сообщения, а в его логах он нужен, чтобы связать письмо с очередью.
        using var scope = logger.BeginScope("Сообщение {notificationMessage}", message.MessageId);
        return await postboxSender.SendAsync(email, stoppingToken);
    }

    internal static (string Text, string Html) FormatBody(MarkdownString bodyString, UserDisplayName displayName, RenderedEntityLink? entityLink)
    {
        var signature = $"\n\n---\n\n{displayName.DisplayName}";

        // Ссылка между телом и подписью. В HTML — кликабельная markdown-ссылка, в plain text —
        // с видимым URL (markdown-ссылка в plain text теряет адрес).
        var markdownLink = entityLink is null ? "" : $"\n\n{entityLink.Markdown.Value}";
        var plainLink = entityLink is null ? "" : $"\n\n{entityLink.PlainText}";

        var emailBody = new MarkdownString(bodyString.Value + markdownLink + signature);

        return (
            Text: bodyString.ToPlainTextWithoutHtmlEscape() + plainLink + signature, // Экранировать HTML в plain text email не нужно
            Html: emailBody.ToHtmlString().Value);
    }
}
