using JoinRpg.Common.PrimitiveTypes;

namespace JoinRpg.Common.Telegram;

public interface ITelegramHtmlPreparer
{
    TelegramHtmlString Prepare(string html);
}
