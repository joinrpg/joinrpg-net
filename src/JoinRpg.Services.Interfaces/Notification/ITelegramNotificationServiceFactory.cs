namespace JoinRpg.Services.Interfaces.Notification;

/// <summary>
/// Временный прикладной контракт, который разрешает отправку в Telegram по ключу бота
/// через фабрику Common.Telegram.
/// </summary>
public interface ITelegramNotificationServiceFactory
{
    /// <param name="botKey">null/пусто — дефолтный бот приложения.</param>
    ITelegramNotificationService GetService(string? botKey);
}
