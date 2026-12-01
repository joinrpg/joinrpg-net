namespace JoinRpg.Common.Telegram;

public interface ITelegramServiceFactory
{
    ITelegramSender GetSender(string? botKey = null);
    ITelegramBotInfoProvider GetBotInfo(string? botKey = null);
    ITelegramChatService GetChats(string? botKey = null);
}
