using System.ComponentModel.DataAnnotations;
using JoinRpg.Common.WebComponents;
using JoinRpg.DomainTypes.Finances;

namespace JoinRpg.Web.Finances.BudgetItems;

/// <summary>
/// Статья бюджета (расход или доход, ADR033) для грида. Вид статьи знает тот, кто её показывает:
/// расходы и доходы приходят из разных webapi. CategoryPath — отображаемый путь категории через «\»
/// (например «Аренда базы\Жилые корпуса»), строится на стороне, отдающей данные.
/// </summary>
/// <param name="OccurredAt">Дата траты (у расхода) или получения денег (у дохода).</param>
/// <param name="Description">Описание (markdown), сырой текст.</param>
/// <param name="MasterId">Мастер статьи; страница правит статью по id, а не по имени.</param>
public record BudgetItemViewModel(
    BudgetItemIdentification BudgetItemId,
    string Name,
    string CategoryPath,
    int PlannedQuantity,
    decimal PlannedPrice,
    int? ActualQuantity,
    decimal? ActualPrice,
    DateOnly? OccurredAt,
    BudgetItemStateView State,
    string MasterName,
    string CreatedByName,
    string? Description = null,
    UserIdentification? MasterId = null)
{
    public decimal PlannedCost => BudgetItemCost.Planned(PlannedQuantity, PlannedPrice);

    public decimal? ActualCost => BudgetItemCost.Actual(ActualQuantity, ActualPrice);

    /// <summary>Ссылка на профиль мастера для колонки «Мастер» грида.</summary>
    public UserLinkViewModel MasterLink => new(MasterId, MasterName, ViewMode.Show);
}

/// <summary>Строка сводки статей бюджета по категории: суммы в разрезе состояний согласования.
/// У доходов «одобрено» — «не удалён», <see cref="ProposedCost"/> не показывается. Итоговая строка
/// помечена <see cref="IsTotal"/>.</summary>
public record BudgetSummaryRowViewModel(
    string CategoryPath,
    decimal ApprovedPlannedCost,
    decimal ApprovedActualCost,
    decimal ProposedCost,
    bool IsTotal = false);

/// <summary>
/// Модель формы создания/редактирования статьи бюджета (расхода или дохода). Description — сырой markdown-текст.
/// Подписи, зависящие от вида статьи, ставит диалог. Границы цен — в <see cref="Validate"/>:
/// RangeAttribute с decimal парсит границы в текущей культуре и падает под не-инвариантной локалью.
/// </summary>
public class BudgetItemEditViewModel : IValidatableObject
{
    /// <summary>Редактируемая статья; <c>null</c> — создание новой.</summary>
    public BudgetItemIdentification? BudgetItemId { get; set; }

    [Display(Name = "Название")]
    [Required(ErrorMessage = "Укажите название")]
    public string Name { get; set; } = "";

    [Display(Name = "Категория")]
    [Required(ErrorMessage = "Укажите категорию")]
    public string CategoryPath { get; set; } = "";

    [Display(Name = "Мастер")]
    [Required(ErrorMessage = "Выберите мастера")]
    public UserIdentification? MasterId { get; set; }

    [Display(Name = "Количество (план)")]
    [Range(1, int.MaxValue, ErrorMessage = "Плановое количество должно быть больше нуля")]
    public int? PlannedQuantity { get; set; }

    [Display(Name = "Цена (план)")]
    public decimal? PlannedPrice { get; set; }

    [Display(Name = "Количество (факт)")]
    [Range(1, int.MaxValue, ErrorMessage = "Фактическое количество должно быть больше нуля")]
    public int? ActualQuantity { get; set; }

    [Display(Name = "Цена (факт)")]
    public decimal? ActualPrice { get; set; }

    [Display(Name = "Дата")]
    public DateOnly? OccurredAt { get; set; }

    [Display(Name = "Описание")]
    public string? Description { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (PlannedQuantity is null or < 1)
        {
            yield return new ValidationResult("Укажите плановое количество", [nameof(PlannedQuantity)]);
        }
        if (PlannedPrice is null or <= 0)
        {
            yield return new ValidationResult("Плановая цена должна быть больше нуля", [nameof(PlannedPrice)]);
        }
        if (PlannedPrice is { } plannedPrice && !BudgetItemMoney.FitsMoneyColumn(plannedPrice))
        {
            yield return new ValidationResult("Плановая цена — не больше двух знаков после запятой", [nameof(PlannedPrice)]);
        }
        if (ActualPrice is <= 0)
        {
            yield return new ValidationResult("Фактическая цена должна быть больше нуля", [nameof(ActualPrice)]);
        }
        if (ActualPrice is { } actualPrice && !BudgetItemMoney.FitsMoneyColumn(actualPrice))
        {
            yield return new ValidationResult("Фактическая цена — не больше двух знаков после запятой", [nameof(ActualPrice)]);
        }
    }
}

internal static class BudgetItemMoney
{
    /// <summary>Цена должна влезать в decimal(18,2) без округления: иначе SQL Server молча
    /// округлит лишние знаки или убьёт запрос arithmetic overflow.</summary>
    public static bool FitsMoneyColumn(decimal price)
        => price <= 9999999999999999.99m && price == decimal.Round(price, 2);
}
