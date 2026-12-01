namespace JoinRpg.Services.Interfaces.Notification;

/// <summary>
/// Временный прикладной контракт отправки, реализуемый адаптером над Common.Telegram.
/// </summary>
public interface ITelegramNotificationService
{
    Task<SendingResult> SendTelegramNotification(TelegramChatId chatId, TelegramHtmlString contents);
    Task<string?> GetMyUserName(CancellationToken cancellationToken);
}
