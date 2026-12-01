using JoinRpg.Common.PrimitiveTypes;

namespace JoinRpg.Common.Telegram;

public sealed record TelegramOutgoingMessage(
    TelegramChatId ChatId,
    string Text,
    TelegramTextFormat Format)
{
    public bool DisableLinkPreview { get; init; } = true;
}

public enum TelegramTextFormat
{
    PlainText,
    Html,
    MarkdownV2,
}

public sealed record TelegramError(
    TelegramErrorKind Kind,
    int? HttpStatusCode,
    int? TelegramErrorCode,
    string? Description,
    TimeSpan? RetryAfter)
{
    public bool IsRetryable => Kind is TelegramErrorKind.RateLimited or TelegramErrorKind.TemporaryUnavailable;
}

public enum TelegramErrorKind
{
    InvalidMessage,
    ChatNotFound,
    RecipientBlocked,
    Forbidden,
    AuthenticationFailed,
    RateLimited,
    TemporaryUnavailable,
    Unknown,
}

public abstract record TelegramSendResult
{
    private protected TelegramSendResult()
    {
    }
}

public sealed record TelegramSendSucceeded(long MessageId) : TelegramSendResult;

public sealed record TelegramSendDisabled : TelegramSendResult;

public sealed record TelegramSendFailed(TelegramError Error) : TelegramSendResult;

public sealed record TelegramBotInfo(long Id, string Username);

public abstract record TelegramBotInfoResult
{
    private protected TelegramBotInfoResult()
    {
    }
}

public sealed record TelegramBotInfoSucceeded(TelegramBotInfo BotInfo) : TelegramBotInfoResult;

public sealed record TelegramBotInfoDisabled : TelegramBotInfoResult;

public sealed record TelegramBotInfoFailed(TelegramError Error) : TelegramBotInfoResult;

public sealed record TelegramBotChat(TelegramChatId ChatId, string Title, TelegramChatKind Kind);

public enum TelegramChatKind
{
    Channel,
    Group,
    Supergroup,
}

public abstract record TelegramRecentChatsResult
{
    private protected TelegramRecentChatsResult()
    {
    }
}

public sealed record TelegramRecentChatsSucceeded(IReadOnlyCollection<TelegramBotChat> Chats) : TelegramRecentChatsResult;

public sealed record TelegramRecentChatsDisabled : TelegramRecentChatsResult;

public sealed record TelegramRecentChatsFailed(TelegramError Error) : TelegramRecentChatsResult;

public enum TelegramChatAccessStatus
{
    Allowed,
    NotMember,
    NoPostingRights,
    Unknown,
}

public abstract record TelegramChatAccessResult
{
    private protected TelegramChatAccessResult()
    {
    }
}

public sealed record TelegramChatAccessSucceeded(TelegramChatAccessStatus Status) : TelegramChatAccessResult;

public sealed record TelegramChatAccessDisabled : TelegramChatAccessResult;

public sealed record TelegramChatAccessFailed(TelegramError Error) : TelegramChatAccessResult;
