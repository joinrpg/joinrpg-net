using JoinRpg.Common.PrimitiveTypes;

namespace JoinRpg.Common.Telegram.Test;

public class TelegramErrorTest
{
    [Theory]
    [InlineData(TelegramErrorKind.InvalidMessage, false)]
    [InlineData(TelegramErrorKind.RateLimited, true)]
    [InlineData(TelegramErrorKind.TemporaryUnavailable, true)]
    [InlineData(TelegramErrorKind.Unknown, false)]
    public void ErrorKind_defines_retryability(TelegramErrorKind kind, bool expected)
        => new TelegramError(kind, null, null, null, null).IsRetryable.ShouldBe(expected);

    [Fact]
    public void OutgoingMessage_disables_link_preview_by_default()
        => new TelegramOutgoingMessage(new TelegramChatId(-1), "x", TelegramTextFormat.Html)
            .DisableLinkPreview.ShouldBeTrue();
}
