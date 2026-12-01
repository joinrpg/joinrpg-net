namespace JoinRpg.Common.Telegram;

public interface ITelegramSender
{
    Task<TelegramSendResult> SendAsync(
        TelegramOutgoingMessage message,
        CancellationToken cancellationToken = default);
}
