using System.ComponentModel.DataAnnotations;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Helpers;

namespace JoinRpg.DataModel;

// ReSharper disable once ClassWithVirtualMembersNeverInherited.Global used by LINQ
public class ProjectFieldDropdownValue : IDeletableSubEntity, IProjectEntity, IValidatableObject
{
    public int ProjectFieldDropdownValueId { get; set; }
    public int ProjectFieldId { get; set; }

    public virtual ProjectField ProjectField { get; set; }

    public int ProjectId { get; set; }

    int IOrderableEntity.Id => ProjectFieldDropdownValueId;

    public virtual Project Project { get; set; }

    bool IDeletableSubEntity.CanBePermanentlyDeleted => !WasEverUsed;

    public bool IsActive { get; set; }

    public bool WasEverUsed { get; set; }

    public bool PlayerSelectable { get; set; }

    [Required]
    public string Label { get; set; }

    public MarkdownDbValue Description { get; set; }

    public MarkdownDbValue MasterDescription { get; set; }

    /// <summary>
    /// Price associated with this value.
    /// </summary>
    public int Price { get; set; }

    /// <summary>
    /// External value for external IT systems
    /// </summary>
    public string? ProgrammaticValue { get; set; }


    public virtual CharacterGroup? CharacterGroup { get; set; }

    public virtual int? CharacterGroupId { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (PlayerSelectable && !ProjectField.EditAccess.CanPlayerEdit())
        {
            yield return new ValidationResult("Can't enable selection for variant, because field is not player-editable");
        }
    }
}
