using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using JoinRpg.DomainTypes.Finances;
using JoinRpg.Helpers;

namespace JoinRpg.DataModel;

/// <summary>
/// Статья бюджета проекта (ADR030, ADR033) — расход или прочий доход (<see cref="Kind"/>). План — всегда, факт — позже (оба Actual* null,
/// пока статья только спланирована). Согласование — состояние <see cref="State"/> плюс история в <see cref="BudgetItemApproval"/>.
/// </summary>
public class BudgetItem : IProjectEntity, ICreatedUpdatedTrackedForEntity, IValidatableObject
{
    [Key]
    public int BudgetItemId { get; set; }

    int IOrderableEntity.Id => BudgetItemId;

    public int ProjectId { get; set; }

    [ForeignKey(nameof(ProjectId))]
    public virtual Project Project { get; set; }

    [Required]
    public string Name { get; set; }

    /// <summary>Описание (markdown).</summary>
    public MarkdownDbValue Description { get; set; } = new MarkdownDbValue();

    /// <summary>Мастер, понёсший расход (по умолчанию — автор, сменяется в форме).</summary>
    [ForeignKey(nameof(MasterId))]
    public virtual User Master { get; set; }
    public int MasterId { get; set; }

    [ForeignKey(nameof(CategoryId))]
    public virtual BudgetCategory Category { get; set; }
    public int CategoryId { get; set; }

    /// <summary>Id всех категорий пути от корня до листа — снапшот на момент создания/смены категории,
    /// по нему грид фильтрует поддерево без рекурсивных запросов (паттерн Character.ParentCharacterGroupIds).</summary>
    [NotMapped]
    public int[] CategoryPathIds
    {
        get => CategoryPathImpl._parentCharacterGroupIds;
        set => CategoryPathImpl.ListIds = value.Select(v => v.ToString()).JoinStrings(",");
    }

    public IntList CategoryPathImpl { get; set; } = new IntList();

    public int PlannedQuantity { get; set; }

    /// <summary>Цена за единицу в рублях (decimal, копейки); количество — <see cref="int"/>.</summary>
    public decimal PlannedPrice { get; set; }

    public int? ActualQuantity { get; set; }

    public decimal? ActualPrice { get; set; }

    /// <summary>Дата (без времени) расхода; может быть указана и у планового расхода (без факта).
    /// Хранилище — datetime: EF6 не умеет DateOnly, доменный тип — <see cref="DateOnly"/>.</summary>
    public DateTime? OccurredAt { get; set; }

    public BudgetItemState State { get; set; }

    /// <summary>Вид статьи (ADR033): расход или прочий доход. После создания не меняется.</summary>
    public BudgetItemKind Kind { get; set; } = BudgetItemKind.Expense;

    public DateTime CreatedAt { get; set; }
    [ForeignKey(nameof(CreatedById))]
    public virtual User CreatedBy { get; set; }
    public int CreatedById { get; set; }

    public DateTime UpdatedAt { get; set; }
    [ForeignKey(nameof(UpdatedById))]
    public virtual User UpdatedBy { get; set; }
    public int UpdatedById { get; set; }

    #region Implementation of IValidatableObject

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(Name))
        {
            yield return new ValidationResult("Expense should have a name", [nameof(Name)]);
        }
        if (PlannedQuantity <= 0)
        {
            yield return new ValidationResult("Planned quantity should be positive", [nameof(PlannedQuantity)]);
        }
        if (PlannedPrice <= 0)
        {
            yield return new ValidationResult("Planned price should be positive", [nameof(PlannedPrice)]);
        }
        if (!FitsMoneyColumn(PlannedPrice))
        {
            yield return new ValidationResult("Planned price should fit decimal(18,2): at most 2 decimal places", [nameof(PlannedPrice)]);
        }
        if ((ActualQuantity is null) != (ActualPrice is null))
        {
            yield return new ValidationResult("Actual quantity and actual price should be filled together",
                [nameof(ActualQuantity), nameof(ActualPrice)]);
        }
        if (ActualQuantity is <= 0)
        {
            yield return new ValidationResult("Actual quantity should be positive", [nameof(ActualQuantity)]);
        }
        if (ActualPrice is <= 0)
        {
            yield return new ValidationResult("Actual price should be positive", [nameof(ActualPrice)]);
        }
        if (ActualPrice is { } actualPrice && !FitsMoneyColumn(actualPrice))
        {
            yield return new ValidationResult("Actual price should fit decimal(18,2): at most 2 decimal places", [nameof(ActualPrice)]);
        }
    }

    /// <summary>Цена должна влезать в decimal(18,2) без округления: иначе SQL Server молча
    /// округлит лишние знаки или убьёт запрос arithmetic overflow.</summary>
    private static bool FitsMoneyColumn(decimal price)
        => price <= 9999999999999999.99m && price == decimal.Round(price, 2);

    #endregion

    Project IProjectEntity.Project => Project;
}
