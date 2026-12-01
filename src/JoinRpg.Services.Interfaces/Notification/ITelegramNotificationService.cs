namespace JoinRpg.Services.Interfaces.Notification;

/// <summary>
/// Временный прикладной контракт отправки, реализуемый адаптером над Common.Telegram.
/// </summary>
[Obsolete("Use JoinRpg.Common.Telegram.ITelegramSender; adapter will be removed next iteration")]
public interface ITelegramNotificationService
{
    Task<SendingResult> SendTelegramNotification(TelegramChatId chatId, TelegramHtmlString contents);
    Task<string?> GetMyUserName(CancellationToken cancellationToken);
}
