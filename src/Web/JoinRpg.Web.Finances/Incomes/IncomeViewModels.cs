using System.ComponentModel.DataAnnotations;
using JoinRpg.Web.Finances.BudgetItems;

namespace JoinRpg.Web.Finances.Incomes;

/// <summary>Факт дохода («Получил») — тело <c>/webapi/{projectId}/incomes/setactual</c>;
/// доменный <c>BudgetItemActual</c> собирает из него контроллер.</summary>
public sealed record IncomeActualDto(int ActualQuantity, decimal ActualPrice, DateOnly OccurredAt);

/// <summary>
/// Модель формы «Получил»: только факт дохода. Мастер без права на деньги записывает факт своего
/// дохода один раз — правка остального ему недоступна (ADR033 §4).
/// </summary>
public class IncomeActualEditViewModel : IValidatableObject
{
    [Display(Name = "Количество (факт)")]
    [Required(ErrorMessage = "Укажите фактическое количество")]
    [Range(1, int.MaxValue, ErrorMessage = "Фактическое количество должно быть больше нуля")]
    public int? ActualQuantity { get; set; }

    [Display(Name = "Цена (факт)")]
    public decimal? ActualPrice { get; set; }

    [Display(Name = "Дата получения")]
    [Required(ErrorMessage = "Укажите дату получения")]
    public DateOnly? OccurredAt { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (ActualPrice is null or <= 0)
        {
            yield return new ValidationResult("Фактическая цена должна быть больше нуля", [nameof(ActualPrice)]);
        }
        if (ActualPrice is { } actualPrice && !BudgetItemMoney.FitsMoneyColumn(actualPrice))
        {
            yield return new ValidationResult("Фактическая цена — не больше двух знаков после запятой", [nameof(ActualPrice)]);
        }
    }

    /// <summary>Тело запроса; вызывать только для валидной формы.</summary>
    public IncomeActualDto ToDto() => new(ActualQuantity!.Value, ActualPrice!.Value, OccurredAt!.Value);
}
