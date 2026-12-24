using Amazon.SimpleEmailV2.Model;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JoinRpg.Common.Postbox;

internal class PostboxSender(
    IOptions<PostboxOptions> options,
    PostboxClientFactory clientFactory,
    ILogger<PostboxSender> logger) : IPostboxSender
{
    public async Task<SendingResult> SendAsync(PostboxMessage message, CancellationToken cancellationToken)
    {
        if (!options.Value.Enabled)
        {
            return SendingResult.Skipped("Отправка через Postbox выключена");
        }

        var client = clientFactory.Get();
        var request = CreateRequest(message);

        try
        {
            var response = await client.SendEmailAsync(request, cancellationToken);

            logger.LogInformation("Отправка письма на адрес {recipientEmail} успешна {sesMessageId}", message.To, response.MessageId);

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
            logger.LogError(badRequestException, "Postbox отверг адрес получателя, повторять бессмысленно. To={to}", message.To.Value);
            return SendingResult.PermanentUserFailure();
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Ошибка отправки email. To={to}, From={from}, ReplyTo={replyTo}, Subject={subject}",
                message.To.Value,
                request.FromEmailAddress,
                string.Join(", ", request.ReplyToAddresses),
                message.Subject);
            throw;
        }
    }

    private static SendEmailRequest CreateRequest(PostboxMessage message) => new()
    {
        Destination = new Destination
        {
            ToAddresses = [message.To.Value],
        },
        Content = new EmailContent
        {
            Simple = new Message
            {
                Subject = ToContent(message.Subject),
                Body = new Body
                {
                    Text = ToContent(message.Text),
                    Html = ToContent(message.Html),
                },
            },
        },
        FromEmailAddress = FormatAddress(message.From),
        ReplyToAddresses = message.ReplyTo is null ? [] : [FormatAddress(message.ReplyTo)],
    };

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

    internal static string FormatAddress(PostboxAddress address)
    {
        // RFC 5322 §3.2.3 specials — display-name must be quoted when it contains any of these
        const string specials = "()<>[]:;@\\,.\"";
        var name = address.DisplayName;
        var needsQuoting = name.Any(specials.Contains);
        var formattedName = needsQuoting
            ? $"\"{name.Replace("\\", "\\\\").Replace("\"", "\\\"")}\""
            : name;
        return $"{formattedName} <{address.Email.Value}>";
    }

    private static Content ToContent(string text) => new()
    {
        Charset = "UTF-8",
        Data = text,
    };
}
