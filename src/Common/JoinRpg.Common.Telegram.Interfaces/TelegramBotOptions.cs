namespace JoinRpg.Common.Telegram;

public class TelegramBotOptions
{
    public long? BotId { get; set; }
    public string? BotSecret { get; set; }
    public string? BotKey { get; set; }
    public bool? Enabled { get; set; }
    public TelegramProxyOptions? Proxy { get; set; }

    public bool IsEnabled => Enabled ?? (BotId is not null && !string.IsNullOrWhiteSpace(BotSecret));
}
