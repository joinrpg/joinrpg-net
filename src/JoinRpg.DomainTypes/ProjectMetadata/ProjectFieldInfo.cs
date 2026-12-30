using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.DomainTypes.Interfaces;
using JoinRpg.Helpers;

namespace JoinRpg.DomainTypes.ProjectMetadata;

public record class ProjectFieldInfo(
    ProjectFieldIdentification Id,
    string Name,
    ProjectFieldType Type,
    FieldBoundTo BoundTo,
    IReadOnlyCollection<ProjectFieldVariant> Variants,
    string Ordering,
    int Price,
    ProjectFieldEditAccess EditAccess,
    MandatoryStatus MandatoryStatus,
    bool ValidForNpc,
    bool IsActive,
    IReadOnlyCollection<CharacterGroupIdentification> GroupsAvailableForIds,
    MarkdownString? Description,
    MarkdownString? MasterDescription,
    bool IncludeInPrint,
    ProjectFieldSettings FieldSettings,
    string? ProgrammaticValue,
    ProjectFieldVisibility ProjectFieldVisibility,
    CharacterGroupIdentification? SpecialGroupId,
    bool WasEverUsed,
    TimeZoneInfo ProjectTimeZone,
    // Правка вариантов тоже считается правкой поля — у вариантов своих отметок нет.
    // Автор — из мастеров проекта; правившего админа сайта без мастерской записи здесь нет (null).
    CreateUpdateMarksInfo Marks)
    : IProjectEntityWithId
{
    private const string CheckboxValueOn = "on";

    private readonly Lazy<VirtualOrderContainer<ProjectFieldVariant>> container
        = VirtualOrderContainerFacade.CreateLazy(Variants, Ordering);

    public IReadOnlyList<ProjectFieldVariant> SortedVariants => container.Value.OrderedItems;

    public ProjectFieldVariant? LastVariant => SortedVariants.LastOrDefault(x => x.IsActive);

    public string GetDisplayValue(string? value, IReadOnlyList<int>? selectedIDs)
    {
        if (Type == ProjectFieldType.Checkbox)
        {
            return value?.StartsWith(CheckboxValueOn) == true ? "☑️" : "☐";
        }

        if (HasValueList)
        {
            return Variants.Where(dv => selectedIDs!.Contains(dv.Id.ProjectFieldVariantId))
                    .Select(dv => dv.Label)
                    .JoinStrings(", ");
        }

        return value ?? "";
    }

    public bool HasValueList => Type.HasValuesList();
    public bool SupportsMassAdding => Type.SupportsMassAdding();
    public bool SupportsMarkdown => Type == ProjectFieldType.Text;
    public bool HasSpecialGroup => HasValueList && BoundTo == FieldBoundTo.Character;

    public bool CanHaveValue { get; } = Type != ProjectFieldType.Header;

    public bool IsMultiLine { get; } = Type == ProjectFieldType.Text;

    public bool SupportsPricing => Type.SupportsPricing();

    public bool SupportsPricingOnField => Type.SupportsPricingOnField();

    public bool HasPrice => SupportsPricing &&
               ((SupportsPricingOnField && Price != 0)
                || (!SupportsPricingOnField &&
                    Variants.Any(v => v.Price != 0)));

    public bool IsName { get; } = FieldSettings.NameField == Id;

    public bool IsDescription { get; } = FieldSettings.DescriptionField == Id;

    /// <summary>
    /// Специальное поле — временной слот расписания
    /// </summary>
    public bool IsTimeSlot => Type == ProjectFieldType.ScheduleTimeSlotField;
    /// <summary>
    /// Специальное поле — слот помещения в расписании
    /// </summary>
    public bool IsRoomSlot => Type == ProjectFieldType.ScheduleRoomField;
    /// <summary>
    /// Специальное поле — ведущий мероприятия (#4512)
    /// </summary>
    public bool IsScheduleAuthor => Type == ProjectFieldType.ScheduleAuthorField;

    public IEnumerable<ProjectFieldVariant> GetPossibleVariants(
        AccessArguments accessArguments,
        IReadOnlyCollection<int> selectedIds)
        => SortedVariants.Where(v =>
            selectedIds.Contains(v.Id.ProjectFieldVariantId) ||
            (v.IsActive && (v.IsPlayerSelectable || accessArguments.MasterAccess))
            );

    int IOrderableEntity.Id => Id.ProjectFieldId;

    int IProjectEntityWithId.ProjectId => Id.ProjectId;

    /// <inheritdoc cref="ProjectFieldEditAccessExtensions.CanPlayerEdit"/>
    public bool CanPlayerEdit => EditAccess.CanPlayerEdit();

    /// <inheritdoc cref="ProjectFieldEditAccessExtensions.ShowOnUnApprovedClaims"/>
    public bool ShowOnUnApprovedClaims => EditAccess.ShowOnUnApprovedClaims();

    public bool HasEditAccess(AccessArguments accessArguments)
    {
        // Доступ к персонажу у игрока появляется только с принятием заявки
        var approvedPlayer = accessArguments.PlayerAccessToCharacter
            && (BoundTo == FieldBoundTo.Character || accessArguments.PlayerAccesToClaim);

        return EditAccess switch
        {
            ProjectFieldEditAccess.MasterOnly => accessArguments.MasterAccess,
            ProjectFieldEditAccess.PlayerAfterApproval => accessArguments.MasterAccess || approvedPlayer,
            ProjectFieldEditAccess.Player => accessArguments.MasterAccess || approvedPlayer || accessArguments.PlayerAccesToClaim,
            _ => throw new ArgumentOutOfRangeException(EditAccess.ToString()),
        };
    }

    public bool HasViewAccess(AccessArguments accessArguments)
    {
        return ProjectFieldVisibility switch
        {
            ProjectFieldVisibility.MasterOnly => accessArguments.MasterAccess,
            ProjectFieldVisibility.PlayerAndMaster when BoundTo == FieldBoundTo.Character => accessArguments.AnyAccessToCharacter,
            ProjectFieldVisibility.PlayerAndMaster when BoundTo == FieldBoundTo.Claim => accessArguments.AnyAccessToClaim,
            ProjectFieldVisibility.Public => true,
            _ => throw new ArgumentOutOfRangeException(ProjectFieldVisibility.ToString())
        };
    }

    /// <summary>
    /// Видит ли поле игрок на своей заявке в этом статусе: может прочитать или поправить его.
    /// Права игрока собираются так же, как для владельца заявки: доступ к персонажу — только
    /// у утверждённой заявки. Поэтому поле, скрытое на непринятой заявке
    /// (<see cref="ShowOnUnApprovedClaims"/>), до утверждения игроку не видно.
    /// </summary>
    public bool IsVisibleToClaimPlayer(ClaimStatus claimStatus)
    {
        var claimPlayer = new AccessArguments(
            MasterAccess: false,
            PlayerAccessToCharacter: claimStatus.IsApproved(),
            PlayerAccesToClaim: true,
            EditAllowed: true,
            GamePlotPublishedToAll: false,
            CharacterPublic: false,
            IsCapitan: false,
            CanManageClaim: false);
        return HasViewAccess(claimPlayer) || HasEditAccess(claimPlayer);
    }

    /// <summary>
    /// Доступно ли поле персонажу. <paramref name="target"/> == <c>null</c> означает «персонажа нет»:
    /// тогда доступны только поля без ограничения по группам.
    /// </summary>
    public bool IsAvailableForTarget(IFieldAvailabilityTarget? target)
        => IsActive
            && (BoundTo == FieldBoundTo.Claim || ValidForNpc || target?.CharacterType != CharacterType.NonPlayer)
            && (GroupsAvailableForIds.Count == 0
                || (target?.ParentGroupIdsToTop.Intersect(GroupsAvailableForIds).Any() ?? false));

    /// <summary>
    /// Обязательно ли поле для персонажа: помечено обязательным и доступно ему (см. <see cref="IsAvailableForTarget"/>).
    /// </summary>
    public bool IsMandatoryForTarget(IFieldAvailabilityTarget? target)
        => MandatoryStatus == MandatoryStatus.Required && IsAvailableForTarget(target);

    public bool IsPublic => ProjectFieldVisibility == ProjectFieldVisibility.Public;

    public bool CanPlayerView => ProjectFieldVisibility != ProjectFieldVisibility.MasterOnly;

    /// <summary>
    /// Проверяет, что список идентификаторов вариантов для присвоения корректен.
    /// Уже установленные варианты можно сохранить любые, а добавить — только то, что предлагает форма
    /// (<see cref="GetPossibleVariants"/>): активный вариант, причём игроку — лишь открытый для игроков.
    /// </summary>
    /// <param name="newVariantIds">Варианты, которые присваиваются.</param>
    /// <param name="existingVariantIds">Варианты, установленные сейчас.</param>
    /// <param name="accessArguments">Права того, кто присваивает.</param>
    /// <param name="allowInactiveVariants">
    /// Разрешить и неактивные варианты, которых нет в текущем значении: восстановление потерянного значения
    /// (DRP, #5529) возвращает то, что было выбрано, даже если вариант с тех пор выключили. Вариант всё равно
    /// обязан принадлежать полю.
    /// </param>
    public void ValidateVariantList(
        IReadOnlyList<int> newVariantIds,
        IReadOnlyList<int> existingVariantIds,
        AccessArguments accessArguments,
        bool allowInactiveVariants = false)
    {
        foreach (var id in newVariantIds.Except(GetAllowedVariantIds(existingVariantIds, accessArguments, allowInactiveVariants)))
        {
            throw new FieldValueInvalidException(Id, Name, id);
        }
    }

    /// <summary>
    /// Идентификаторы вариантов, которые можно присвоить полю. Правило одно для сохранения
    /// (<see cref="ValidateVariantList"/>) и для повторного показа присланной формы
    /// (<see cref="FieldWithValue.WithPostedValue"/>).
    /// </summary>
    /// <inheritdoc cref="ValidateVariantList" path="/param"/>
    internal IEnumerable<int> GetAllowedVariantIds(
        IReadOnlyList<int> existingVariantIds,
        AccessArguments accessArguments,
        bool allowInactiveVariants = false)
        => GetPossibleVariants(accessArguments, existingVariantIds)
            .Concat(allowInactiveVariants ? Variants.Where(v => !v.IsActive) : [])
            .Select(v => v.Id.ProjectFieldVariantId);

    public override string ToString() => $"ProjectFieldInfo(Id={Id}, Name=\"{Name}\")";
}
