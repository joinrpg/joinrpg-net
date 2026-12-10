
using Amazon.SimpleEmailV2.Model;
using JoinRpg.Data.Interfaces;
using JoinRpg.Interfaces;
using JoinRpg.Markdown;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JoinRpg.Services.Notifications.Senders.PostboxEmail;

internal class PostboxSenderJobService(
    IOptions<PostboxOptions> options,
    PostboxClientFactory postboxClientFactory,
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
        var recipient = message.NotificationAddress.AsEmail();
        var client = postboxClientFactory.Get();
        var sender = await userRepository.GetRequiredUserInfoExtended(message.Message.Initiator);
        var entityLink = linkRenderer.RenderEntityLink(message.Message.EntityReference);
        Body body = FormatBody(message.Message.Body, sender.DisplayName, entityLink);

        var request = new SendEmailRequest
        {
            Destination = new Destination
            {
                ToAddresses = [recipient.Value]
            },
            Content = new EmailContent
            {
                Simple = new Message
                {
                    Body = body,
                    Subject = ToContent(message.Message.Header),
                }
            },
            FromEmailAddress = FormatAddress(sender.DisplayName.DisplayName, notificationOptions.Value.ServiceAccountEmail),
            ReplyToAddresses = [FormatAddress(sender.DisplayName.DisplayName, sender.Email.Value)],
        };

        try
        {
            var response = await client.SendEmailAsync(request, stoppingToken);

            logger.LogInformation("Отправка сообщения {notificationMessage} на адрес {recipientEmail} успешна {sesMessageId}", message.MessageId, recipient, response.MessageId);

            return SendingResult.Success();
        }
        catch (LimitExceededException limitException)
        {
            logger.LogError(limitException, "Превышен лимит для отправки писем, измените настройки Postbox");
            return SendingResult.CommonFailure();
        }
        catch (BadRequestException badRequestException) when (IsInvalidRecipientError(badRequestException.Message))
        {
            // Postbox не понравился адрес получателя — ретраи не помогут, у адреса ничего не изменится.
            logger.LogError(
                badRequestException,
                "Postbox отверг адрес получателя, повторять бессмысленно. Сообщение {notificationMessage}, To={to}",
                message.MessageId,
                string.Join(", ", request.Destination.ToAddresses));
            return SendingResult.PermanentUserFailure();
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Ошибка отправки email. To={to}, From={from}, ReplyTo={replyTo}, Subject={subject}",
                string.Join(", ", request.Destination.ToAddresses),
                request.FromEmailAddress,
                string.Join(", ", request.ReplyToAddresses),
                request.Content.Simple.Subject.Data);
            throw;
        }
    }

    /// <summary>
    /// Отличает «Postbox не принял адрес получателя» от остальных BadRequest (их причина неизвестна, их всё ещё ретраим).
    /// </summary>
    /// <remarks>
    /// Postbox (SES) сообщает об этом текстом вида <c>validation failed: invalid “to” addresses</c>,
    /// кода ошибки для такого случая в API нет. Кавычки вокруг <c>to</c> встречаются и типографские, и обычные.
    /// </remarks>
    internal static bool IsInvalidRecipientError(string message)
        => message.Contains("invalid", StringComparison.OrdinalIgnoreCase)
            && (message.Contains("“to”", StringComparison.OrdinalIgnoreCase)
                || message.Contains("\"to\"", StringComparison.OrdinalIgnoreCase)
                || message.Contains("'to'", StringComparison.OrdinalIgnoreCase));

    internal static Body FormatBody(MarkdownString bodyString, UserDisplayName displayName, RenderedEntityLink? entityLink)
    {
        var signature = $"\n\n---\n\n{displayName.DisplayName}";

        // Ссылка между телом и подписью. В HTML — кликабельная markdown-ссылка, в plain text —
        // с видимым URL (markdown-ссылка в plain text теряет адрес).
        var markdownLink = entityLink is null ? "" : $"\n\n{entityLink.Markdown.Value}";
        var plainLink = entityLink is null ? "" : $"\n\n{entityLink.PlainText}";

        var emailBody = new MarkdownString(bodyString.Value + markdownLink + signature);

        var body = new Body
        {
            Text = ToContent(bodyString.ToPlainTextWithoutHtmlEscape() + plainLink + signature), // Экранировать HTML в plain text email не нужно
            Html = ToContent(emailBody.ToHtmlString().Value),
        };
        return body;
    }

    private static Content ToContent(string text)
    {
        return new Content
        {
            Charset = "UTF-8",
            Data = text,
        };
    }

    internal static string FormatAddress(string addressName, string email)
    {
        // RFC 5322 §3.2.3 specials — display-name must be quoted when it contains any of these
        const string specials = "()<>[]:;@\\,.\"";
        var needsQuoting = addressName.Any(specials.Contains);
        var formattedName = needsQuoting
            ? $"\"{addressName.Replace("\\", "\\\\").Replace("\"", "\\\"")}\""
            : addressName;
        return $"{formattedName} <{email}>";
    }
}
