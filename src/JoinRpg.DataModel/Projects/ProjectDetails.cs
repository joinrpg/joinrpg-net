using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using JoinRpg.DomainTypes.ProjectMetadata;

namespace JoinRpg.DataModel;

public class ProjectDetails : IValidatableObject
{
    [Key] public int ProjectId { get; set; }
    public MarkdownDbValue ClaimApplyRules { get; set; } = new MarkdownDbValue();
    public MarkdownDbValue ProjectAnnounce { get; set; } = new MarkdownDbValue();

    public bool EnableManyCharacters { get; set; }

    /// <summary>
    /// Весь сюжет игры опубликован для всех, вместе с мастерскими материалами. Включается только у закрытого проекта.
    /// Не связано с публикацией отдельной вводной игрокам (<see cref="PlotElement.Published"/>), см. docs/plot-visibility.md.
    /// </summary>
    public bool PublishPlot { get; set; }

    public bool FinanceWarnOnOverPayment { get; set; } = true;
    public bool PreferentialFeeEnabled { get; set; } = false;
    public MarkdownDbValue PreferentialFeeConditions { get; set; } = new MarkdownDbValue();

    /// <summary>
    /// Показывать игроку, что мешает его регистрации на игре (в домене — <c>ProjectCheckInSettings.ShowCheckInBlockersToPlayers</c>).
    /// Имя историческое: раньше флаг включал модуль регистрации.
    /// </summary>
    public bool EnableCheckInModule { get; set; } = false;
    public bool CheckInProgress { get; set; } = false;
    public bool AutoAcceptClaims { get; set; } = false;
    public bool EnableAccommodation { get; set; } = false;

    /// <summary>
    /// Могут ли игроки сами приглашать друг друга к совместному проживанию (в домене —
    /// <c>ProjectAccommodationSettings.PlayerInvitesEnabled</c>). Выключение запрещает игрокам
    /// создавать новые приглашения, уже отправленные принимаются и отзываются как раньше;
    /// мастерское «поселить вместе» (#5656) не затрагивается.
    /// </summary>
    public bool AccommodationInvitesEnabled { get; set; } = true;

    /// <summary>
    ///   Null = bound to player name
    ///   Other value = bound to that field
    /// </summary>
    public virtual ProjectField? CharacterNameField { get; set; }
    /// <summary>
    ///     Null = no character description
    ///     Other value = bound to that field
    /// </summary>
    public virtual ProjectField? CharacterDescription { get; set; }

    /// <summary>
    /// If schedule module enabled on project
    /// </summary>
    public bool ScheduleEnabled { get; set; }

    public string FieldsOrdering { get; set; }

    public string? PlotFoldersOrdering { get; set; }

    /// <summary>
    /// Порядок мастеров (VirtualOrderContainer по ProjectAclId), ADR019.
    /// </summary>
    public string? MastersOrdering { get; set; }

    [ForeignKey(nameof(DefaultTemplateCharacter))]
    public int? DefaultTemplateCharacterId { get; set; }

    public virtual Character? DefaultTemplateCharacter { get; set; }

    [ForeignKey(nameof(DefaultProjectRolesList))]
    public int? DefaultProjectRolesListId { get; set; }

    public virtual ProjectRolesList? DefaultProjectRolesList { get; set; }

    public int? ClonedFromProjectId { get; set; }

    public Project? ClonedFromProject { get; set; }

    public bool DisableKogdaIgraMapping { get; set; }

    public ProjectCloneSettings ProjectCloneSettings { get; set; } = ProjectCloneSettings.CanBeClonedByMaster;

    public MandatoryStatus RequireRealName { get; set; } = MandatoryStatus.Optional;
    public MandatoryStatus RequireTelegram { get; set; } = MandatoryStatus.Optional;
    public MandatoryStatus RequireVkontakte { get; set; } = MandatoryStatus.Optional;
    public MandatoryStatus RequirePhone { get; set; } = MandatoryStatus.Optional;

    public MandatoryStatus RequirePassport { get; set; } = MandatoryStatus.Optional;
    public MandatoryStatus RequireRegistrationAddress { get; set; } = MandatoryStatus.Optional;
    public MandatoryStatus RequireBirthDate { get; set; } = MandatoryStatus.Optional;
    public bool IsPublicProject { get; set; } = true;

    /// <summary>
    /// Часовой пояс проекта — IANA-идентификатор, например <c>Europe/Moscow</c>.
    /// </summary>
    [Required, MaxLength(64)]
    public string TimeZoneId { get; set; } = "Europe/Moscow";

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (CharacterNameField != null)
        {
            if (CharacterNameField.FieldType != ProjectFieldType.String || CharacterNameField.FieldBoundTo != FieldBoundTo.Character)
            {
                yield return new ValidationResult("Incorrect type of field", [nameof(CharacterNameField)]);
            }
        }
        if (CharacterDescription != null &&
            (CharacterDescription.FieldType != ProjectFieldType.Text || CharacterDescription.FieldBoundTo != FieldBoundTo.Character))
        {
            yield return new ValidationResult("Incorrect type of field", [nameof(CharacterDescription)]);
        }
    }
}
