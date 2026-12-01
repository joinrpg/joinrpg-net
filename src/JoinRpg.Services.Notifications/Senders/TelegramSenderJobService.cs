using System.Net;
using JoinRpg.Common.Telegram;
using JoinRpg.Data.Interfaces;
using JoinRpg.Markdown;
using JoinRpg.Services.Interfaces.Notification;
using Microsoft.Extensions.Options;

namespace JoinRpg.Services.Notifications.Senders;

internal class TelegramSenderJobService(
    IOptions<TelegramLoginOptions> telegramLoginOptions,
    ITelegramServiceFactory telegramServiceFactory,
    ITelegramHtmlPreparer htmlPreparer,
    IUserRepository userRepository,
    INotificationEntityLinkRenderer linkRenderer
    ) : ISenderJob
{
    public static NotificationChannel Channel => NotificationChannel.Telegram;

    public NotificationChannel InstanceChannel => Channel;

    public bool Enabled => telegramLoginOptions.Value.Enabled;

    public async Task<SendingResult> SendAsync(TargetedNotificationMessageForRecipient message, CancellationToken stoppingToken)
    {
        var entityLink = linkRenderer.RenderEntityLink(message.Message.EntityReference);
        TelegramHtmlString html;
        if (message.Message.SkipSignature)
        {
            html = FormatMessage(message.Message.Header, message.Message.Body, entityLink);
        }
        else
        {
            var sender = await userRepository.GetRequiredUserInfoHeader(message.Message.Initiator);
            html = FormatMessage(message.Message.Header, message.Message.Body, entityLink, sender.DisplayName);
        }

        var prepared = htmlPreparer.Prepare(html.Contents);
        var result = await telegramServiceFactory.GetSender().SendAsync(
            new TelegramOutgoingMessage(message.NotificationAddress.AsTelegram(), prepared.Contents, TelegramTextFormat.Html),
            stoppingToken);
        return result switch
        {
            TelegramSendSucceeded => SendingResult.Success(),
            TelegramSendDisabled => SendingResult.Skipped(),
            TelegramSendFailed failed => MapFailure(failed.Error),
            _ => throw new ArgumentOutOfRangeException(nameof(result)),
        };
    }

    internal static TelegramHtmlString FormatMessage(string header, MarkdownString body, RenderedEntityLink? entityLink, UserDisplayName? displayName = null)
    {
        // Заголовок — жирным и отдельной строкой, потом пустая строка, тело, ссылка, затем (если не
        // пропущена) подпись курсивом. Теги <strong>/<em>/<a> переживают ITelegramHtmlPreparer.
        // Заголовок — обычный текст, а не markdown, поэтому размечаем его сразу как HTML: иначе
        // символы вроде * или _ внутри темы рассылки развалили бы выделение.
        var linkPart = entityLink is null ? "" : $"\n\n{entityLink.Markdown.Value}";
        var signaturePart = displayName is null ? "" : $"\n\n_{displayName.DisplayName}_";
        var bodyHtml = new MarkdownString($"{body.Value}{linkPart}{signaturePart}").ToTelegramHtmlString();
        return new TelegramHtmlString($"<strong>{WebUtility.HtmlEncode(header)}</strong>\n\n{bodyHtml.Contents}");
    }

    private static SendingResult MapFailure(TelegramError error) => error.Kind switch
    {
        TelegramErrorKind.RecipientBlocked
            or TelegramErrorKind.ChatNotFound
            or TelegramErrorKind.Forbidden
            or TelegramErrorKind.InvalidMessage
            => SendingResult.PermanentUserFailure(),
        TelegramErrorKind.RateLimited
            or TelegramErrorKind.TemporaryUnavailable
            or TelegramErrorKind.AuthenticationFailed
            or TelegramErrorKind.Unknown
            => SendingResult.CommonFailure() with { RetryAfter = error.RetryAfter },
        _ => throw new ArgumentOutOfRangeException(nameof(error), error.Kind, "Unknown Telegram error kind."),
    };
}
