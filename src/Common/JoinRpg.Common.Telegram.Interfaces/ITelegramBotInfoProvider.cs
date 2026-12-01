namespace JoinRpg.Common.Telegram;

public interface ITelegramBotInfoProvider
{
    Task<TelegramBotInfoResult> GetMeAsync(CancellationToken cancellationToken = default);
}
