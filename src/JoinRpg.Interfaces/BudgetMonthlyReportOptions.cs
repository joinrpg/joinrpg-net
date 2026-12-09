using System.ComponentModel.DataAnnotations;

namespace JoinRpg.Interfaces;

/// <summary>Настройки джобы ежемесячного финансового отчёта в Telegram (секция "BudgetMonthlyReport").
/// TelegramChatId читается биндером конфигурации через TypeConverter (см. TypedEntityId).</summary>
public record class BudgetMonthlyReportOptions
{
    /// <summary>Chat id Telegram-канала для отчёта (отрицательный для каналов/супергрупп).
    /// Проверяется при старте: <c>required</c> биндер не проверяет.</summary>
    [Required]
    public required TelegramChatId TelegramChatId { get; set; }

    /// <summary>Режим отправки: Daily — каждый день (отладка), Monthly — 16-го числа в 12:00 МСК.</summary>
    public BudgetMonthlyReportSchedule Schedule { get; set; } = BudgetMonthlyReportSchedule.Daily;
}

public enum BudgetMonthlyReportSchedule
{
    Daily,
    Monthly,
}
