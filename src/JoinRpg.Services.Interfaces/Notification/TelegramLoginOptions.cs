namespace JoinRpg.Services.Interfaces.Notification;

public class TelegramLoginOptions
{
    public required string BotName { get; set; }
    public required long? BotId { get; set; }
    public required string BotSecret { get; set; }

    public bool Enabled => !string.IsNullOrWhiteSpace(BotName);
}
