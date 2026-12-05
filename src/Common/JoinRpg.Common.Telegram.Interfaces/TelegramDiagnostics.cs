namespace JoinRpg.Common.Telegram;

/// <summary>Имена диагностики Telegram-транспорта, доступные без ссылки на реализацию.</summary>
public static class TelegramDiagnostics
{
    /// <summary>Имя meter Telegram-транспорта — для регистрации в OpenTelemetry.</summary>
    public const string MeterName = "JoinRpg.Common.Telegram";
}
