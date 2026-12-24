using Amazon.Runtime;
using Amazon.SimpleEmailV2;
using Amazon.SimpleEmailV2.Model;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace JoinRpg.Common.Postbox.Test;

public class PostboxSenderTest
{
    private static readonly PostboxMessage Message = new()
    {
        To = new Email("player@example.com"),
        From = new PostboxAddress("Ivanov, Ivan", new Email("support@example.com")),
        ReplyTo = new PostboxAddress("Master", new Email("master@example.com")),
        Subject = "Тема",
        Text = "Текст",
        Html = "<p>Текст</p>",
    };

    [Fact]
    public async Task Success_PassesMessageAsIs()
    {
        using var client = new FakeClient(() => new SendEmailResponse { MessageId = "id" });

        var result = await Send(client, Message);

        result.ShouldBe(SendingResult.Success());
        var request = client.Requests.ShouldHaveSingleItem();
        request.Destination.ToAddresses.ShouldBe(["player@example.com"]);
        request.FromEmailAddress.ShouldBe("\"Ivanov, Ivan\" <support@example.com>");
        request.ReplyToAddresses.ShouldBe(["Master <master@example.com>"]);

        var content = request.Content.Simple;
        content.Subject.Data.ShouldBe("Тема");
        content.Body.Text.Data.ShouldBe("Текст");
        content.Body.Html.Data.ShouldBe("<p>Текст</p>");
        new[] { content.Subject, content.Body.Text, content.Body.Html }.ShouldAllBe(part => part.Charset == "UTF-8");
    }

    [Fact]
    public async Task WithoutReplyTo_SendsNoReplyToAddresses()
    {
        using var client = new FakeClient(() => new SendEmailResponse());

        _ = await Send(client, Message with { ReplyTo = null });

        client.Requests.ShouldHaveSingleItem().ReplyToAddresses.ShouldBeEmpty();
    }

    [Fact]
    public async Task LimitExceeded_IsCommonFailure()
    {
        using var client = new FakeClient(() => throw new LimitExceededException("limit"));

        (await Send(client, Message)).ShouldBe(SendingResult.CommonFailure());
    }

    [Fact]
    public async Task InvalidRecipient_IsPermanentUserFailure()
    {
        using var client = new FakeClient(() => throw new BadRequestException("validation failed: invalid “to” addresses"));

        (await Send(client, Message)).ShouldBe(SendingResult.PermanentUserFailure());
    }

    [Fact]
    public async Task OtherBadRequest_IsRethrown()
    {
        using var client = new FakeClient(() => throw new BadRequestException("Email address is not verified"));

        _ = await Should.ThrowAsync<BadRequestException>(() => Send(client, Message));
    }

    [Fact]
    public async Task Disabled_IsSkippedWithoutRequest()
    {
        using var client = new FakeClient(() => new SendEmailResponse());

        var result = await Send(client, Message, enabled: false);

        result.IsSkipped.ShouldBeTrue();
        client.Requests.ShouldBeEmpty();
    }

    private static Task<SendingResult> Send(FakeClient client, PostboxMessage message, bool enabled = true)
    {
        var options = Options.Create(new PostboxOptions { Enabled = enabled });
        var sender = new PostboxSender(options, new FakeClientFactory(options, client), NullLogger<PostboxSender>.Instance);
        return sender.SendAsync(message, CancellationToken.None);
    }

    private class FakeClientFactory(IOptions<PostboxOptions> options, IAmazonSimpleEmailServiceV2 client) : PostboxClientFactory(options)
    {
        public override IAmazonSimpleEmailServiceV2 Get() => client;
    }

    private class FakeClient(Func<SendEmailResponse> respond) : AmazonSimpleEmailServiceV2Client(
        new AnonymousAWSCredentials(),
        new AmazonSimpleEmailServiceV2Config { ServiceURL = "https://postbox.invalid" })
    {
        public List<SendEmailRequest> Requests { get; } = [];

        public override Task<SendEmailResponse> SendEmailAsync(SendEmailRequest request, CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            return Task.FromResult(respond());
        }
    }
}
