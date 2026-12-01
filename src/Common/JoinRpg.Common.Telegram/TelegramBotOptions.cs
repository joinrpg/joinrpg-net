namespace JoinRpg.Common.Telegram;

public class TelegramBotOptions
{
    public long? BotId { get; set; }
    public string? BotSecret { get; set; }
    public string? BotKey { get; set; }
    public bool? Enabled { get; set; }
    public TelegramProxyOptions? Proxy { get; set; }

    public bool IsEnabled => Enabled ?? (BotId is not null && !string.IsNullOrWhiteSpace(BotSecret));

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
