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
/// Подписи, зависящие от вида статьи, ставит диалог.
/// Проверки — атрибутами на свойствах, а не через <see cref="IValidatableObject"/>: его вызывают, только когда
/// прошли все атрибуты, и пользователь увидел бы ошибки в два приёма. Границы цен — не RangeAttribute:
/// с decimal он парсит границы в текущей культуре и падает под не-инвариантной локалью.
/// </summary>
public class BudgetItemEditViewModel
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
    [CustomValidation(typeof(BudgetItemEditViewModel), nameof(ValidatePlannedQuantity))]
    public int? PlannedQuantity { get; set; }

    [Display(Name = "Цена (план)")]
    [Required(ErrorMessage = "Укажите плановую цену")]
    [CustomValidation(typeof(BudgetItemEditViewModel), nameof(ValidatePlannedPrice))]
    public decimal? PlannedPrice { get; set; }

    [Display(Name = "Количество (факт)")]
    [Range(1, int.MaxValue, ErrorMessage = "Фактическое количество должно быть больше нуля")]
    [CustomValidation(typeof(BudgetItemEditViewModel), nameof(ValidateActualQuantity))]
    public int? ActualQuantity { get; set; }

    [Display(Name = "Цена (факт)")]
    [CustomValidation(typeof(BudgetItemEditViewModel), nameof(ValidateActualPrice))]
    public decimal? ActualPrice { get; set; }

    [Display(Name = "Дата")]
    public DateOnly? OccurredAt { get; set; }

    [Display(Name = "Описание")]
    public string? Description { get; set; }

    /// <summary>
    /// Подставить пропущенные количества новой статьи: план — из факта, иначе единица; факт (если указана
    /// его цена) — из плана. При правке пустое количество — ошибка валидации, подставлять нечего.
    /// </summary>
    public void FillMissingQuantities()
    {
        if (BudgetItemId is not null)
        {
            return;
        }
        PlannedQuantity ??= ActualQuantity ?? 1;
        if (ActualPrice is not null)
        {
            ActualQuantity ??= PlannedQuantity;
        }
    }

    public static ValidationResult? ValidatePlannedQuantity(int? quantity, ValidationContext context)
        => quantity is null && ((BudgetItemEditViewModel)context.ObjectInstance).BudgetItemId is not null
            ? new ValidationResult("Укажите плановое количество", [nameof(PlannedQuantity)])
            : ValidationResult.Success;

    public static ValidationResult? ValidatePlannedPrice(decimal? price, ValidationContext context)
        => BudgetItemMoney.ValidatePrice(price, "Плановая цена", nameof(PlannedPrice));

    public static ValidationResult? ValidateActualQuantity(int? quantity, ValidationContext context)
        => quantity is null && (BudgetItemEditViewModel)context.ObjectInstance is { BudgetItemId: not null, ActualPrice: not null }
            ? new ValidationResult("Укажите фактическое количество", [nameof(ActualQuantity)])
            : ValidationResult.Success;

    public static ValidationResult? ValidateActualPrice(decimal? price, ValidationContext context)
        => price is null && ((BudgetItemEditViewModel)context.ObjectInstance).ActualQuantity is not null
            ? new ValidationResult("Укажите фактическую цену", [nameof(ActualPrice)])
            : BudgetItemMoney.ValidatePrice(price, "Фактическая цена", nameof(ActualPrice));
}

internal static class BudgetItemMoney
{
    /// <summary>Границы введённой цены; пустую цену не проверяет.</summary>
    public static ValidationResult? ValidatePrice(decimal? price, string label, string memberName)
        => price switch
        {
            <= 0 => new ValidationResult($"{label} должна быть больше нуля", [memberName]),
            { } value when !FitsMoneyColumn(value) => new ValidationResult($"{label} — не больше двух знаков после запятой", [memberName]),
            _ => ValidationResult.Success,
        };

    /// <summary>Цена должна влезать в decimal(18,2) без округления: иначе SQL Server молча
    /// округлит лишние знаки или убьёт запрос arithmetic overflow.</summary>
    public static bool FitsMoneyColumn(decimal price)
        => price <= 9999999999999999.99m && price == decimal.Round(price, 2);
}
