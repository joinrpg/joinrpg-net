namespace JoinRpg.Common.Telegram;

internal static class TelegramBotOptionsValidator
{
    internal static string? Validate(TelegramBotOptions options)
    {
        if (options.Enabled == false)
        {
            return null;
        }

        var hasBotId = options.BotId is not null;
        var hasBotSecret = !string.IsNullOrWhiteSpace(options.BotSecret);
        if (options.Enabled == true && (!hasBotId || !hasBotSecret))
        {
            return "Telegram:BotId and Telegram:BotSecret are required when Telegram:Enabled is true.";
        }

        if (hasBotId != hasBotSecret)
        {
            return "Telegram:BotId and Telegram:BotSecret must be configured together.";
        }

        return null;
    }
}
