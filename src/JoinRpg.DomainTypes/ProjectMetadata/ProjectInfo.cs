using JoinRpg.DomainTypes.ProjectMetadata.Accommodation;
using JoinRpg.DomainTypes.ProjectMetadata.Payments;
using JoinRpg.Helpers;

namespace JoinRpg.DomainTypes.ProjectMetadata;

/// <summary>
/// Метаданные проекта: настройки, поля, мастера, дерево групп. Собираются на каждый запрос и кешируются на его время.
/// </summary>
/// <remarks>
/// Большие тексты и редко нужные данные (анонс, правила подачи, условия льготного взноса, карточки КогдаИгры)
/// сюда не кладём — они в <see cref="ProjectDetails"/> (docs/project-entities.md).
/// </remarks>
public record class ProjectInfo
{
    private readonly Lazy<VirtualOrderContainer<ProjectFieldInfo>> sortedFieldsContainer;

    public IReadOnlyList<ProjectFieldInfo> SortedFields => sortedFieldsContainer.Value.OrderedItems;

    private readonly Lazy<VirtualOrderContainer<ProjectFieldInfo>> sortedActiveFieldsContainer;

    public IReadOnlyList<ProjectFieldInfo> SortedActiveFields => sortedActiveFieldsContainer.Value.OrderedItems;

    public ProjectIdentification ProjectId { get; }
    public ProjectName ProjectName { get; }
    public IReadOnlyCollection<ProjectFieldInfo> UnsortedFields { get; }
    public ProjectFieldInfo? CharacterNameField { get; }
    public ProjectFieldInfo? CharacterDescriptionField { get; }

    public ProjectFieldInfo? TimeSlotField { get; }
    public ProjectFieldInfo? RoomField { get; }

    /// <summary>
    /// Поле «ведущий мероприятия» — третье специальное поле расписания (#4512). Если его нет или
    /// оно не заполнено, ведущим пункта программы считается игрок утверждённой заявки.
    /// </summary>
    public ProjectFieldInfo? ScheduleAuthorField { get; }

    public ProjectFieldSettings ProjectFieldSettings { get; }
    public ProjectFinanceSettings ProjectFinanceSettings { get; }

    /// <summary>Настройки проживания проекта: включён ли модуль и какие типы заведены (ADR015)</summary>
    public ProjectAccommodationSettings AccommodationSettings { get; }

    /// <summary>Дерево групп персонажей проекта.</summary>
    public ProjectGroupTree GroupTree { get; }

    /// <summary>
    /// Действующие мастера проекта, в сохранённом порядке (ADR019, §5). Только они дают доступ (ADR019, §2):
    /// все проверки прав смотрят сюда. Немастерам показывать — через <see cref="GetMastersVisibleTo"/>.
    /// </summary>
    public IReadOnlyCollection<ProjectMasterInfo> Masters { get; }

    // Строка порядка (ProjectAclId через запятую) снаружи не нужна: порядок уже применён к Masters,
    // а меняют его через сущность. Хранится, только чтобы With* пересобрали ProjectInfo с тем же порядком.
    private readonly string? mastersOrdering;

    /// <summary>
    /// Бывшие мастера — сняты с проекта, доступа не дают. Ни одна проверка прав сюда не смотрит.
    /// </summary>
    public IReadOnlyCollection<ProjectMasterInfo> FormerMasters { get; }

    private readonly IReadOnlyCollection<ProjectMasterInfo> allMasters;

    public string FieldsOrdering { get; }

    /// <summary>
    /// Весь сюжет игры опубликован для всех, вместе с мастерскими материалами. Публикация отдельной вводной
    /// игрокам — другое понятие, см. docs/plot-visibility.md.
    /// </summary>
    public bool PublishPlot { get; }
    public ProjectCloneSettings CloneSettings { get; }
    public ProjectCheckInSettings ProjectCheckInSettings { get; }

    public ProjectLifecycleStatus ProjectStatus { get; }
    /// <summary>Проект можно менять обычными операциями. Для вопросов чтения — <see cref="IsArchived"/> (ADR023).</summary>
    public bool IsActive => ProjectStatus.AllowsChanges();

    /// <summary>Проект в архиве.</summary>
    public bool IsArchived => ProjectStatus.IsArchived();

    public DateOnly CreateDate { get; }

    public ProjectScheduleSettings ProjectScheduleSettings { get; }

    public ProjectProfileRequirementSettings ProfileRequirementSettings { get; }
    public ProjectClaimSettings ClaimSettings { get; }
    public IReadOnlyCollection<ProjectRolesList> ProjectRolesLists { get; }

    public ProjectRolesListIdentification? DefaultRolesListId { get; }

    /// <summary>Часовой пояс проекта.</summary>
    public TimeZoneInfo TimeZone { get; }

    public ProjectInfo(
        ProjectIdentification projectId,
        ProjectName projectName,
        string ordering,
        IReadOnlyCollection<ProjectFieldInfo> unsortedFields,
        ProjectFieldSettings projectFieldSettings,
        ProjectFinanceSettings projectFinanceSettings,
        ProjectAccommodationSettings accommodationSettings,
        ProjectGroupTree groupTree,
        // Все мастера в любом статусе — делятся на Masters и FormerMasters здесь.
        IReadOnlyCollection<ProjectMasterInfo> masters,
        string? mastersOrdering,
        bool publishPlot,
        ProjectCheckInSettings projectCheckInSettings,
        ProjectLifecycleStatus projectStatus,
        ProjectScheduleSettings projectScheduleSettings,
        ProjectCloneSettings projectCloneSettings,
        DateOnly createDate,
        ProjectProfileRequirementSettings profileRequirementSettings,
        ProjectClaimSettings projectClaimSettings,
        IReadOnlyCollection<ProjectRolesList> projectRolesLists,
        ProjectRolesListIdentification? defaultRolesListId,
        TimeZoneInfo timeZone)
    {
        UnsortedFields = unsortedFields;
        ProjectId = projectId;
        ProjectName = projectName;
        FieldsOrdering = ordering;
        sortedFieldsContainer = VirtualOrderContainerFacade.CreateLazy(unsortedFields, ordering);
        sortedActiveFieldsContainer = VirtualOrderContainerFacade.CreateLazy(unsortedFields.Where(f => f.IsActive), ordering);
        ProjectFieldSettings = projectFieldSettings;
        ProjectFinanceSettings = projectFinanceSettings;
        AccommodationSettings = accommodationSettings;
        CharacterNameField = projectFieldSettings.NameField is ProjectFieldIdentification nameField ? GetStoredFieldReference(nameField) : null;

        CharacterDescriptionField = projectFieldSettings.DescriptionField is ProjectFieldIdentification descriptionField ? GetStoredFieldReference(descriptionField) : null;

        TimeSlotField = UnsortedFields.SingleOrDefault(f => f.Type == ProjectFieldType.ScheduleTimeSlotField && f.IsActive);
        RoomField = UnsortedFields.SingleOrDefault(f => f.Type == ProjectFieldType.ScheduleRoomField && f.IsActive);
        ScheduleAuthorField = UnsortedFields.SingleOrDefault(f => f.Type == ProjectFieldType.ScheduleAuthorField && f.IsActive);

        GroupTree = groupTree;
        allMasters = masters;
        this.mastersOrdering = mastersOrdering;
        Masters = VirtualOrderContainerFacade.Create(masters.Where(m => m.Status == ProjectAclStatus.Active), mastersOrdering).OrderedItems;
        FormerMasters = [.. masters.Where(m => m.Status != ProjectAclStatus.Active)];
        PublishPlot = publishPlot;
        ProjectCheckInSettings = projectCheckInSettings;
        ProjectStatus = projectStatus;
        ProjectScheduleSettings = projectScheduleSettings;
        CloneSettings = projectCloneSettings;
        CreateDate = createDate;
        ProfileRequirementSettings = profileRequirementSettings;
        ClaimSettings = projectClaimSettings;
        ProjectRolesLists = projectRolesLists;
        DefaultRolesListId = defaultRolesListId;
        TimeZone = timeZone;
    }

    /// <summary>Поле проекта по идентификатору, включая выключенные.</summary>
    /// <exception cref="JoinRpgEntityNotFoundException">Поля с таким id в проекте нет.</exception>
    public ProjectFieldInfo GetFieldById(ProjectFieldIdentification id)
    {
        if (id.ProjectId != ProjectId)
        {
            throw new InvalidOperationException();
        }
        return UnsortedFields.SingleOrDefault(f => f.Id.ProjectFieldId == id.ProjectFieldId)
            ?? throw new JoinRpgEntityNotFoundException(id.ProjectFieldId, "ProjectField");
    }

    /// <summary>
    /// Поле, на которое ссылаются настройки проекта. Промах здесь — порча данных, а не «не найдено»:
    /// пусть будет 500 с записью в логе, а не тихий 404 на всех страницах проекта (#6504).
    /// </summary>
    private ProjectFieldInfo GetStoredFieldReference(ProjectFieldIdentification id)
        => UnsortedFields.SingleOrDefault(f => f.Id == id)
            ?? throw new InvalidOperationException($"Настройки проекта {ProjectId} ссылаются на поле {id}, которого в проекте нет");

    public ProjectFieldVariant? GetVariantByGroupIdOrDefault(CharacterGroupIdentification characterGroupIdentification)
    {
        return UnsortedFields.SelectMany(pf => pf.Variants).SingleOrDefault(pfv => pfv.CharacterGroupId == characterGroupIdentification);
    }

    public bool HasMasterAccess(UserIdentification? userId, Permission permission = Permission.None)
    {
        return Masters.Any(acl => acl.UserId == userId && acl.Permissions.Contains(permission));
    }

    /// <summary>
    /// Вправе ли пользователь клонировать этот проект (<see cref="CloneSettings"/>). Статус проекта не важен:
    /// архивные проекты тоже клонируют.
    /// </summary>
    /// <remarks>То же правило для списка проектов в форме — <c>ProjectPredicates.ForCloning</c>, менять вместе.</remarks>
    public bool CanBeClonedBy(UserIdentification? userId) => CloneSettings switch
    {
        ProjectCloneSettings.CanBeClonedByAnyone => true,
        ProjectCloneSettings.CanBeClonedByMaster => HasMasterAccess(userId),
        _ => false,
    };

    /// <summary>
    /// Вправе ли пользователь подтверждать и отклонять финансовую операцию, проведённую через способ оплаты
    /// <paramref name="paymentTypeId"/>: мастер с правом на деньги — любую, мастер — владелец способа оплаты —
    /// поступления на свой счёт.
    /// </summary>
    /// <remarks>
    /// Нужна ли операции модерация вообще, здесь не проверяется — это свойство операции, а не прав.
    /// Отключённые способы оплаты в <see cref="ProjectFinanceSettings"/> есть: их владелец подтверждает уже поданные операции.
    /// </remarks>
    public bool CanModerateFinanceOperation(PaymentTypeIdentification? paymentTypeId, UserIdentification? userId)
    {
        if (HasMasterAccess(userId, Permission.CanManageMoney))
        {
            return true;
        }

        return paymentTypeId is not null
            && HasMasterAccess(userId)
            && ProjectFinanceSettings.GetPaymentByIdOrDefault(paymentTypeId)?.User.UserId == userId;
    }

    /// <summary>
    /// Включённые способы оплаты, которыми пользователь может отметить оплату по заявке игрока.
    /// </summary>
    /// <remarks>
    /// Финансовому мастеру проекта и самому игроку заявки доступны все способы (оплата игрока уйдёт
    /// на модерацию). Прочим мастерам — только их собственные: они отмечают деньги, полученные лично.
    /// </remarks>
    public IReadOnlyCollection<PaymentTypeInfo> GetAvailablePaymentTypesForUser(
        UserIdentification userId,
        UserIdentification claimPlayerId)
    {
        var canUseAnyPaymentType = userId == claimPlayerId || HasMasterAccess(userId, Permission.CanManageMoney);
        return [.. ProjectFinanceSettings.PaymentTypes
            .Where(pt => pt.Enabled)
            .Where(pt => canUseAnyPaymentType || pt.User.UserId == userId)];
    }

    /// <summary>
    /// Мастера, которых можно показать этому пользователю (ADR019, §3): мастеру проекта — все действующие,
    /// остальным, включая анонима, — только публичные. Порядок — как в <see cref="Masters"/>.
    /// </summary>
    public IReadOnlyCollection<ProjectMasterInfo> GetMastersVisibleTo(UserIdentification? viewer)
        => HasMasterAccess(viewer) ? Masters : PublicMasters;

    /// <summary>
    /// Публичные действующие мастера — то, что видят все, кто не мастер проекта (ADR019, §3).
    /// Порядок — как в <see cref="Masters"/>.
    /// </summary>
    public IReadOnlyCollection<ProjectMasterInfo> PublicMasters => [.. Masters.Where(m => m.IsPublic)];

    public Permission[] GetMasterAccess(UserIdentification currentUser) => GetActiveMasterOrDefault(currentUser)?.Permissions ?? [];

    /// <summary>
    /// Мастер для показа: ищется среди всех, включая бывших (<see cref="FormerMasters"/>), — у старой заявки
    /// ответственным может остаться уже снятый мастер. Для прав и выбора ответственного —
    /// <see cref="GetActiveMasterOrDefault"/>.
    /// </summary>
    public ProjectMasterInfo GetMasterById(UserIdentification userId)
        => GetMasterByIdOrDefault(userId)
            ?? throw new KeyNotFoundException($"Мастер {userId} не найден в проекте {ProjectId}");

    /// <summary>
    /// Мастер для показа или <c>null</c>, если пользователя среди мастеров нет (включая бывших) —
    /// например, для автора старого комментария, чья запись ACL удалена вместе с ним.
    /// </summary>
    public ProjectMasterInfo? GetMasterByIdOrDefault(UserIdentification userId)
        => allMasters.FirstOrDefault(m => m.UserId == userId);

    /// <summary>
    /// Действующий мастер проекта или <c>null</c>, если такого нет или он снят (ADR019, §2).
    /// </summary>
    public ProjectMasterInfo? GetActiveMasterOrDefault(UserIdentification userId)
        => Masters.FirstOrDefault(m => m.UserId == userId);

    public ProjectMasterInfo GetDefaultResponsibleMaster()
        => Masters.FirstOrDefault(m => m.IsOwner)
            ?? Masters.OrderBy(m => m.UserId.Value).First();

    public bool HasEditRolesAccess(UserIdentification? userId)
    {
        return HasMasterAccess(userId, Permission.CanEditRoles) && IsActive;
    }

    /// <summary>
    /// Можно ли настраивать группы персонажей (создание, правка, порядок). В отличие от
    /// <see cref="HasEditRolesAccess"/>, разрешено и в заблокированном проекте: группы заводят заново
    /// при восстановлении (ADR023). Удаление группы перевешивает персонажей, поэтому для него — <see cref="HasEditRolesAccess"/>.
    /// </summary>
    public bool HasEditGroupsAccess(UserIdentification? userId)
        => HasMasterAccess(userId, Permission.CanEditRoles) && !IsArchived;

    // For tests
    internal ProjectInfo WithAddedField(ProjectFieldInfo field)
    {
        ProjectFieldInfo[] fields = [field, .. UnsortedFields];

        return new ProjectInfo(ProjectId, ProjectName, FieldsOrdering, fields,
            ProjectFieldSettings, ProjectFinanceSettings, AccommodationSettings, GroupTree,
            allMasters, mastersOrdering, PublishPlot, ProjectCheckInSettings, ProjectStatus,
            ProjectScheduleSettings, CloneSettings, CreateDate, ProfileRequirementSettings, ClaimSettings,
            ProjectRolesLists, DefaultRolesListId, TimeZone);
    }

    internal ProjectInfo WithChangedStatus(ProjectLifecycleStatus projectLifecycleStatus)
    {
        return new ProjectInfo(ProjectId, ProjectName, FieldsOrdering, UnsortedFields,
            ProjectFieldSettings, ProjectFinanceSettings, AccommodationSettings,
            GroupTree,
            allMasters, mastersOrdering, PublishPlot, ProjectCheckInSettings,
            projectLifecycleStatus,
            ProjectScheduleSettings, CloneSettings, CreateDate, ProfileRequirementSettings, ClaimSettings,
            ProjectRolesLists, DefaultRolesListId, TimeZone);
    }

    internal ProjectInfo WithAllowManyClaims(bool strictlyOneCharacter)
    {
        return new ProjectInfo(ProjectId, ProjectName, FieldsOrdering, UnsortedFields,
            ProjectFieldSettings, ProjectFinanceSettings, AccommodationSettings,
            GroupTree,
            allMasters, mastersOrdering, PublishPlot, ProjectCheckInSettings,
            ProjectStatus,
            ProjectScheduleSettings, CloneSettings, CreateDate, ProfileRequirementSettings, ClaimSettings with { StrictlyOneCharacter = strictlyOneCharacter },
            ProjectRolesLists, DefaultRolesListId, TimeZone);
    }

    internal ProjectInfo WithProjectFinanceSettings(ProjectFinanceSettings projectFinanceSettings)
    {
        return new ProjectInfo(ProjectId, ProjectName, FieldsOrdering, UnsortedFields,
            ProjectFieldSettings, projectFinanceSettings, AccommodationSettings,
            GroupTree,
            allMasters, mastersOrdering, PublishPlot, ProjectCheckInSettings,
            ProjectStatus,
            ProjectScheduleSettings, CloneSettings, CreateDate, ProfileRequirementSettings, ClaimSettings,
            ProjectRolesLists, DefaultRolesListId, TimeZone);
    }

    internal ProjectInfo WithProfileRequirementSettings(ProjectProfileRequirementSettings profileRequirementSettings)
    {
        return new ProjectInfo(ProjectId, ProjectName, FieldsOrdering, UnsortedFields,
            ProjectFieldSettings, ProjectFinanceSettings, AccommodationSettings,
            GroupTree,
            allMasters, mastersOrdering, PublishPlot, ProjectCheckInSettings,
            ProjectStatus,
            ProjectScheduleSettings, CloneSettings, CreateDate, profileRequirementSettings, ClaimSettings,
            ProjectRolesLists, DefaultRolesListId, TimeZone);
    }

    /// <summary>
    /// Группа проекта по «сырому» идентификатору. Единственный метод про группы, который остаётся
    /// на <see cref="ProjectInfo"/>: только здесь известен <see cref="ProjectId"/>, чтобы собрать
    /// <see cref="CharacterGroupIdentification"/>.
    /// </summary>
    public CharacterGroupInfo GetGroupById(int id)
        => GroupTree.GetGroupById(new CharacterGroupIdentification(ProjectId, id));

    /// <exception cref="JoinRpgEntityNotFoundException">Сетки ролей с таким id в проекте нет.</exception>
    public ProjectRolesList GetRolesListById(ProjectRolesListIdentification id)
    {
        return GetRolesListByIdOrDefault(id)
            ?? throw new JoinRpgEntityNotFoundException(id.ProjectRolesListId, "ProjectRolesList");
    }

    /// <summary>Сетка ролей проекта или <c>null</c>, если такой сетки нет.</summary>
    public ProjectRolesList? GetRolesListByIdOrDefault(ProjectRolesListIdentification id)
        => ProjectRolesLists.SingleOrDefault(x => x.ProjectRolesListId == id);

    /// <summary>
    /// Для операций, допустимых и в архиве (комментарии и т. п.): запрещает только заблокированный проект (ADR023).
    /// </summary>
    public ProjectInfo EnsureNotBlocked()
        => ProjectStatus == ProjectLifecycleStatus.Blocked ? throw new ProjectBlockedException(ProjectId) : this;

    /// <summary>
    /// Для операций, допустимых и в заблокированном проекте (ACL, сетки ролей): запрещает только архив (ADR023).
    /// </summary>
    public ProjectInfo EnsureNotArchived()
        => IsArchived ? throw new ProjectDeactivatedException(ProjectId) : this;

    public ProjectInfo EnsureProjectActive() => ProjectStatus switch
    {
        ProjectLifecycleStatus.Blocked => throw new ProjectBlockedException(ProjectId),
        _ when !IsActive => throw new ProjectDeactivatedException(ProjectId),
        _ => this,
    };

    /// <summary>
    /// Ответственный по правилам групп: мастер ближайшей группы, иначе мастер по умолчанию. Правило, чей мастер
    /// уже снят с проекта, пропускается — новая заявка не должна достаться снятому мастеру.
    /// </summary>
    public ProjectMasterInfo SelectResponsibleMaster(IEnumerable<CharacterGroupIdentification> allCharacterGroups)
    {
        foreach (var rule in GroupTree.ResponsibleMasterRules)
        {
            if (allCharacterGroups.Contains(rule.Id) && GetActiveMasterOrDefault(rule.ResponsibleMasterId!) is { } master)
            {
                return master;
            }
        }

        return GetDefaultResponsibleMaster();
    }
}

public record ProjectProfileRequirementSettings(
    MandatoryStatus RequireRealName,
    MandatoryStatus RequireTelegram,
    MandatoryStatus RequireVkontakte,
    MandatoryStatus RequirePhone,
    MandatoryStatus RequirePassport,
    MandatoryStatus RequireRegistrationAddress,
    MandatoryStatus RequireBirthDate)
{
    public static readonly ProjectProfileRequirementSettings AllNotRequired
        = new(MandatoryStatus.Optional, MandatoryStatus.Optional, MandatoryStatus.Optional, MandatoryStatus.Optional, MandatoryStatus.Optional, MandatoryStatus.Optional, MandatoryStatus.Optional);

    public bool PassportRequested => RequirePassport != MandatoryStatus.Optional;
    public bool RegistrationAddressRequested => RequireRegistrationAddress != MandatoryStatus.Optional;
    public bool BirthDateRequested => RequireBirthDate != MandatoryStatus.Optional;

    /// <summary>
    /// Проект запрашивает защищённые данные (паспорт, адрес регистрации, дату рождения) — мастер
    /// увидит их только с согласия игрока на заявке. Согласие открывает только запрошенное:
    /// смотреть <see cref="PassportRequested"/>, <see cref="RegistrationAddressRequested"/> и
    /// <see cref="BirthDateRequested"/> по каждому полю.
    /// </summary>
    public bool SensitiveDataRequired => PassportRequested || RegistrationAddressRequested || BirthDateRequested;

    /// <summary>
    /// Проект стал запрашивать защищённые данные, которых не запрашивал в <paramref name="previous"/>.
    /// Согласие игрока давалось на прежний набор, поэтому на новый его нужно спрашивать заново.
    /// </summary>
    public bool RequestsNewSensitiveDataComparedTo(ProjectProfileRequirementSettings previous)
        => (PassportRequested && !previous.PassportRequested)
        || (RegistrationAddressRequested && !previous.RegistrationAddressRequested)
        || (BirthDateRequested && !previous.BirthDateRequested);
}

public record ProjectClaimSettings(
    CharacterIdentification? DefaultTemplate,
    bool StrictlyOneCharacter,
    bool AutoAcceptClaims,
    bool IsAcceptingClaims,
    bool IsPublicProject,
    DateOnly? ClaimsOpenedDate = null);
