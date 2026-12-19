using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using JoinRpg.DomainTypes.Finances;
using JoinRpg.Helpers;

namespace JoinRpg.DataModel;

/// <summary>
/// Категория статьи бюджета (ADR030, ADR033) — узел дерева на проект. Путь от корня денормализован в
/// <see cref="ParentCategoriesImpl"/> (паттерн CharacterGroup.ParentGroupsImpl). Явных операций
/// удаления на первом этапе нет — IsActive всегда true.
/// </summary>
public class BudgetCategory : IProjectEntity, IDeletableSubEntity
{
    [Key]
    public int BudgetCategoryId { get; set; }

    int IOrderableEntity.Id => BudgetCategoryId;

    public int ProjectId { get; set; }

    [ForeignKey(nameof(ProjectId))]
    public virtual Project Project { get; set; }

    [Required]
    public string Name { get; set; }

    public int? ParentCategoryId { get; set; }

    [ForeignKey(nameof(ParentCategoryId))]
    public virtual BudgetCategory? ParentCategory { get; set; }

    /// <summary>Id категорий от корня до родителя включительно — снапшот пути (паттерн CharacterGroup.ParentGroupsImpl).</summary>
    [NotMapped]
    public int[] ParentCategoryIds
    {
        get => ParentCategoriesImpl._parentCharacterGroupIds;
        set => ParentCategoriesImpl.ListIds = value.Select(v => v.ToString()).JoinStrings(",");
    }

    public IntList ParentCategoriesImpl { get; set; } = new IntList();

    public bool IsActive { get; set; } = true;

    /// <summary>Вид статей категории (ADR033): деревья категорий расходов и доходов не пересекаются.</summary>
    public BudgetItemKind Kind { get; set; } = BudgetItemKind.Expense;

    public bool CanBePermanentlyDeleted => false;

    Project IProjectEntity.Project => Project;
}
