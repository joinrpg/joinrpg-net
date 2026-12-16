using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.PrimitiveTypes.Users;
using JoinRpg.Dal.Impl.Repositories;
using JoinRpg.DataModel.Extensions;
using JoinRpg.Domain;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.DomainTypes.Characters.Claims.Accommodation;
using JoinRpg.DomainTypes.Characters.Claims.Finances;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.DomainTypes.ProjectMetadata.Payments;
using JoinRpg.DomainTypes.Users;

namespace JoinRpg.DataModel.Mocks;

public class MockedProject
{
    public Project Project { get; }
    public CharacterGroup Group { get; }
    // Auth проставлен, потому что без него падает тестовый хелпер, строящий UserInfoExtended из мока
    // (UserInfoTestExtensions), — а он нужен всем, кто собирает UserInfoExtended из EF-сущностей мока
    // (например колонка контактов в сетке ролей).
    public User Player { get; } = new User() { UserId = 1, PrefferedName = "Player", Email = "player@example.com", Claims = new HashSet<Claim>(), Auth = new UserAuthDetails() { UserId = 1, EmailConfirmed = true } };
    private UserInfoExtended PlayerInfoTemplate { get; } = new UserInfoExtended(new UserIdentification(1), Social: new UserSocialNetworks(null, null, null, null, ContactsAccessType.Public), [], [], [], IsAdmin: false, SelectedAvatar: null, new Email("player@example.com"), EmailConfirmed: true, new UserFullName(new PrefferedName("Player"), null, null, null), false, null, HasPassword: false);

    /// <summary>
    /// <see cref="UserInfoExtended"/> игрока, согласованный с заявками мока.
    /// </summary>
    /// <remarks>
    /// Именно свойство, а не поле: правила заявки читают <see cref="UserInfoExtended.ActiveClaims"/>, и
    /// если зафиксировать его на момент создания мока, заявки, созданные тестом позже, туда не
    /// попадут — а правила молча решат, что заявок у игрока нет.
    /// </remarks>
    public UserInfoExtended PlayerInfo => PlayerInfoTemplate with
    {
        ActiveClaims = [.. Player.Claims
            .Where(claim => claim.ClaimStatus.IsActive())
            .Select(claim => new UserClaimInfo(claim.GetId(), claim.ClaimStatus))],
    };
    public User Master { get; } = new User() { UserId = 2, PrefferedName = "Master", Email = "master@example.com", Claims = new HashSet<Claim>(), Auth = new UserAuthDetails() { UserId = 2, EmailConfirmed = true } };

    private UserInfoExtended MasterInfoTemplate { get; } = new UserInfoExtended(new UserIdentification(2), Social: new UserSocialNetworks(null, null, null, null, ContactsAccessType.Public), [], [], [], IsAdmin: false, SelectedAvatar: null, new Email("master@example.com"), EmailConfirmed: true, new UserFullName(new PrefferedName("Master"), null, null, null), false, null, HasPassword: false);

    /// <summary>
    /// <see cref="UserInfoExtended"/> мастера, согласованный с заявками мока.
    /// </summary>
    /// <inheritdoc cref="PlayerInfo" path="/remarks"/>
    public UserInfoExtended MasterInfo => MasterInfoTemplate with
    {
        ActiveClaims = [.. Master.Claims
            .Where(claim => claim.ClaimStatus.IsActive())
            .Select(claim => new UserClaimInfo(claim.GetId(), claim.ClaimStatus))],
    };

    /// <summary>Дополнительные мастера, заведённые тестом через <see cref="CreateMaster"/>.</summary>
    private readonly Dictionary<int, User> extraMasters = [];

    /// <summary>
    /// Ещё один мастер проекта с полным набором прав. Нужен там, где операция различает двух
    /// мастеров, — например при смене ответственного за заявку.
    /// </summary>
    public User CreateMaster(string name = "Master2")
    {
        var userId = 100 + extraMasters.Count;
        var user = new User
        {
            UserId = userId,
            PrefferedName = name,
            Email = $"master{userId}@example.com",
            Claims = new HashSet<Claim>(),
        };

        var acl = ProjectAcl.CreateRootAcl(userId, "Мастер");
        acl.User = user;
        acl.Project = Project;
        acl.ProjectId = Project.ProjectId;
        Project.ProjectAcls.Add(acl);

        extraMasters.Add(userId, user);
        return user;
    }

    /// <summary>
    /// <see cref="UserInfoExtended"/> известного моку пользователя; <c>null</c> для всех остальных.
    /// </summary>
    public UserInfoExtended? TryGetUserInfo(UserIdentification userId)
        => userId.Value switch
        {
            1 => PlayerInfo,
            2 => MasterInfo,
            _ => extraMasters.TryGetValue(userId.Value, out var user) ? CreateUserInfo(user) : null,
        };

    /// <summary>EF-сущность известного моку пользователя; <c>null</c> для всех остальных.</summary>
    public User? TryGetUser(int userId)
        => userId switch
        {
            1 => Player,
            2 => Master,
            _ => extraMasters.GetValueOrDefault(userId),
        };

    private static UserInfoExtended CreateUserInfo(User user)
        => new(
            new UserIdentification(user.UserId),
            Social: new UserSocialNetworks(null, null, null, null, ContactsAccessType.Public),
            [], [], [],
            IsAdmin: false,
            SelectedAvatar: null,
            new Email(user.Email),
            EmailConfirmed: true,
            new UserFullName(PrefferedName.FromOptional(user.PrefferedName), null, null, null),
            false,
            null,
            HasPassword: false);

    public ProjectFieldInfo MasterOnlyFieldInfo { get; set; }
    public ProjectFieldInfo HideForUnApprovedClaimInfo { get; set; }

    public ProjectFieldInfo CharacterFieldInfo { get; set; }
    public ProjectFieldInfo PublicFieldInfo { get; set; }

    public Character Character { get; }

    public ProjectInfo ProjectInfo { get; private set; }

    public MockedProject()
    {
        var acl = ProjectAcl.CreateRootAcl(Master.UserId, "Главный мастер", isOwner: true);
        acl.User = Master;
        Master.ProjectAcls.Add(acl);
        Project = new Project()
        {
            Active = true,
            IsAcceptingClaims = true,
            ProjectAcls = [acl,],
            ProjectFields = [],
            Characters = [],
            CharacterGroups = [],
            Claims = [],
            Details = new ProjectDetails(),
            PaymentTypes = [],
            ProjectFeeSettings = [],
            ProjectName = "Mocked project",
            KogdaIgraGames = [],
            ProjectRolesLists = [],
            ProjectBadgeTemplates = [],
            ProjectAccommodationTypes = [],
            ProjectRoomCategories = [],
        };

        // Навигационные свойства ACL заполняем, как это сделал бы реальный запрос с Include:
        // по ним считается, в каких проектах пользователь мастерит (тестовый хелпер UserInfoTestExtensions).
        acl.Project = Project;

        var rootGroup = CreateCharacterGroup();
        rootGroup.IsRoot = true;
        // Корневая группа публична в любом проекте — её такой создаёт ProjectService.AddProject,
        // и на этом стоит правило «у публичной группы есть публичный путь наверх».
        rootGroup.IsPublic = true;
        Group = CreateCharacterGroup();

        ProjectInfo = ProjectMetadataRepository.CreateInfoFromProject(Project, new(Project.ProjectId));

        MasterOnlyFieldInfo = CreateField("Master only", canPlayerEdit: false, showOnUnApprovedClaims: true, projectFieldVisibility: ProjectFieldVisibility.MasterOnly);
        CharacterFieldInfo = CreateField("Visible & Editorable field", canPlayerEdit: true, showOnUnApprovedClaims: true);
        HideForUnApprovedClaimInfo = CreateField("Hide on unapproved", canPlayerEdit: true, showOnUnApprovedClaims: false);
        PublicFieldInfo = CreateField("Public", projectFieldVisibility: ProjectFieldVisibility.Public, canPlayerEdit: false, showOnUnApprovedClaims: true);



        Character = CreateCharacter("Some Character");
    }

    public ProjectFieldInfo CreateField(string name, ProjectFieldVisibility projectFieldVisibility = ProjectFieldVisibility.PlayerAndMaster, bool canPlayerEdit = false,
        bool showOnUnApprovedClaims = false, bool isPublic = false,
        CharacterGroupIdentification[]? availForIds = null, ProjectFieldType fieldType = ProjectFieldType.String,
        MandatoryStatus mandatoryStatus = MandatoryStatus.Optional)
    {
        availForIds ??= [];
        // Прод хранит три независимых флага (ProjectField.IsPublic/CanPlayerView/CanPlayerEdit), а
        // ProjectFieldVisibility выводится из первых двух (ProjectFieldVisibilityExtensions.FromFlags; «публичное,
        // но скрыто от игрока» в нём невыразимо). Из сочетаний видимости и права менять
        // невозможно только одно: «игрок может менять поле, которого он не видит» —
        // её запрещают правила настроек поля (FieldSettingsRules в JoinRpg.Domain, их проверяет сервис;
        // в форме поля — ProjectFieldFormViewModel.Validate). А вот
        // «публичное + игрок может менять» настраивается свободно, и мок обязан её поддерживать.
        if (canPlayerEdit && projectFieldVisibility == ProjectFieldVisibility.MasterOnly)
        {
            throw new InvalidOperationException(
                "Поле, видимое только мастерам, не может быть доступно игроку на редактирование: "
                + "настройка полей запрещает такую комбинацию (нельзя скрыть поле от игрока и одновременно разрешить ему менять его).");
        }
        var id = new ProjectFieldIdentification(ProjectInfo.ProjectId, ProjectInfo.UnsortedFields.GetNextId());
        var field = new ProjectFieldInfo(id, name, fieldType, FieldBoundTo.Character, [], "", 0, CanPlayerEdit: canPlayerEdit, ShowOnUnApprovedClaims: showOnUnApprovedClaims,
            MandatoryStatus: mandatoryStatus, ValidForNpc: true, IsActive: true, GroupsAvailableForIds: availForIds, Description: new MarkdownDbValue(),
            MasterDescription: new MarkdownDbValue(),
            IncludeInPrint: true, FieldSettings: ProjectInfo.ProjectFieldSettings,
            ProgrammaticValue: null,
            ProjectFieldVisibility: projectFieldVisibility,
            SpecialGroupId: null,
            WasEverUsed: false,
            ProjectTimeZone: ProjectInfo.TimeZone,
            Marks: new CreateUpdateMarksInfo(DateTime.UnixEpoch, null, DateTime.UnixEpoch, null)
            );

        ProjectInfo = ProjectInfo.WithAddedField(field);

        return field;
    }

    public void ReInitProjectInfo()
    {
        // Имитация перечитывания Project из БД (см. ProjectMetadataWriteRepository.Refresh): в бою
        // свежий запрос с Include подтягивает navigation-свойства даже тем сущностям, которые были
        // добавлены в рамках мутации "на лету" (например новый ProjectAcl без явно проставленного
        // User) — lazy loading для них не сработал бы, а реальный реload сработает.
        foreach (var acl in Project.ProjectAcls)
        {
            acl.User ??= new User { UserId = acl.UserId, PrefferedName = $"User{acl.UserId}", Email = $"user{acl.UserId}@example.com", Claims = [], Auth = new UserAuthDetails() { UserId = acl.UserId } };
            acl.Project ??= Project;
        }

        foreach (var paymentType in Project.PaymentTypes)
        {
            paymentType.User ??= Project.ProjectAcls.FirstOrDefault(a => a.UserId == paymentType.UserId)?.User
                ?? new User { UserId = paymentType.UserId, PrefferedName = $"User{paymentType.UserId}", Email = $"user{paymentType.UserId}@example.com", Claims = [] };
        }

        // Имитация relationship fixup EF6: если дефолтная сетка ролей проставлена только
        // навигационным свойством (сущность добавлена в рамках текущей мутации и ещё не имела Id),
        // подтягиваем сгенерированный Id в FK-свойство — как это делает реальный DbContext при SaveChanges.
        if (Project.Details.DefaultProjectRolesList is { } defaultRolesList)
        {
            Project.Details.DefaultProjectRolesListId = defaultRolesList.ProjectRolesListId;
        }

        ProjectInfo = ProjectMetadataRepository.CreateInfoFromProject(Project, new(Project.ProjectId));
    }

    public CharacterGroup CreateCharacterGroup(bool skipReinit = false)
    {
        var id = Project.CharacterGroups.GetNextId();
        var characterGroup = new CharacterGroup
        {
            Project = Project,
            ProjectId = Project.ProjectId,

            CharacterGroupId = id,
            CharacterGroupName = "test_" + id,
            IsActive = true,
            // В бою коллекция всегда материализована (EF); без неё обход подписок падает NRE.
            Subscriptions = [],
            // То же для CanBePermanentlyDeleted (удаление спецгруппы вместе с вариантом поля).
            DirectlyRelatedPlotElements = [],
        };
        Project.CharacterGroups.Add(characterGroup);

        return characterGroup;
    }

    public Character CreateCharacter(string name)
    {
        var character = new Character
        {
            IsActive = true,
            IsAcceptingClaims = true,
            ParentCharacterGroupIds = [Project.CharacterGroups.Single(x => x.IsRoot).CharacterGroupId],
            CharacterId = Project.Characters.GetNextId(),
            Claims = [],
            Project = Project,
            CharacterName = name,
            // В бою коллекция всегда материализована (EF); без неё обход подписок падает NRE.
            Subscriptions = [],
        };

        Project.Characters.Add(character);

        return character;
    }

    /// <summary>
    /// Слот — шаблон роли, из которого при утверждении заявки создаётся настоящий персонаж.
    /// </summary>
    /// <param name="slotLimit">Сколько персонажей ещё можно создать; <c>null</c> — без ограничения.</param>
    public Character CreateSlot(string name, int? slotLimit = null)
    {
        var slot = CreateCharacter(name);
        slot.CharacterType = CharacterType.Slot;
        slot.CharacterSlotLimit = slotLimit;
        return slot;
    }

    /// <summary>
    /// Сюжеты проекта. Отдельная коллекция, а не навигация <see cref="DataModel.Project"/>: её у
    /// проекта нет, а write-хэндл грузит сюжеты отдельным запросом.
    /// </summary>
    public List<PlotElement> PlotElements { get; } = [];

    /// <summary>
    /// Сюжет, привязанный напрямую к перечисленным персонажам.
    /// </summary>
    public PlotElement CreatePlotElement(params Character[] targetCharacters)
    {
        var plotElement = new PlotElement
        {
            PlotElementId = PlotElements.GetNextId(),
            Project = Project,
            ProjectId = Project.ProjectId,
            TargetCharacters = [.. targetCharacters],
            TargetGroups = [],
        };
        PlotElements.Add(plotElement);
        return plotElement;
    }

    /// <summary>
    /// Спецгруппа — группа, в которую персонаж попадает автоматически по значению поля; руками
    /// положить туда нельзя. Создаётся дочерней к корню, как её создаёт <c>FieldSetupServiceImpl</c>.
    /// </summary>
    public CharacterGroup CreateSpecialGroup()
    {
        var group = CreateCharacterGroup();
        group.IsSpecial = true;
        group.ParentCharacterGroupIds = [Project.RootGroup.CharacterGroupId];
        return group;
    }

    /// <summary>
    /// Поле-дропдаун с единственным вариантом, к которому привязана спецгруппа. Так на сайте
    /// настраивают «поле B доступно тем, кто выбрал вариант X поля A»: персонаж попадает в
    /// спецгруппу варианта автоматически, по значению поля.
    /// </summary>
    /// <remarks>
    /// Именно <see cref="AddField"/>, а не <see cref="CreateField"/>: поле должно быть настоящей
    /// сущностью проекта, иначе оно исчезнет при пересборке метаданных (<see cref="ReInitProjectInfo"/>).
    /// </remarks>
    public (ProjectFieldInfo Field, ProjectFieldVariant Variant) AddDropdownFieldWithSpecialGroup(
        string name,
        CharacterGroup variantSpecialGroup)
    {
        var field = AddField(f =>
        {
            f.FieldName = name;
            f.FieldType = ProjectFieldType.Dropdown;
            f.FieldBoundTo = FieldBoundTo.Character;
            f.CanPlayerView = true;
            f.CanPlayerEdit = true;
            f.ValidForNpc = true;
            f.ValuesOrdering = "";
            f.DropdownValues =
            [
                new ProjectFieldDropdownValue
                {
                    ProjectFieldDropdownValueId = 1,
                    Label = name + "-вариант",
                    IsActive = true,
                    PlayerSelectable = true,
                    ProjectId = Project.ProjectId,
                    Project = Project,
                    CharacterGroup = variantSpecialGroup,
                    CharacterGroupId = variantSpecialGroup.CharacterGroupId,
                },
            ];
        });

        return (field, field.Variants.Single());
    }

    public ProjectFieldInfo CreateConditionalField(CharacterGroup conditionGroup)
    {
        return CreateField("CondField", availForIds: [new(ProjectInfo.ProjectId, conditionGroup.CharacterGroupId)]);
    }

    public ProjectFieldInfo AddField(Action<ProjectField> setup)
    {
        var field = new ProjectField();
        field.Project = Project;
        field.ProjectId = Project.ProjectId;
        field.ProjectFieldId = Project.ProjectFields.GetNextId();
        field.FieldName ??= "test_" + field.ProjectFieldId;
        field.AvailableForCharacterGroupIds = [];
        field.IsActive = true;
        setup(field);
        Project.ProjectFields.Add(field);
        ReInitProjectInfo();
        return ProjectInfo.GetFieldById(new ProjectFieldIdentification(new ProjectIdentification(Project.ProjectId), field.ProjectFieldId));
    }

    /// <summary>
    /// Доменный агрегат (ADR013) для персонажа мока — зеркало <c>CharacterInfoMapper</c>.
    /// </summary>
    /// <remarks>
    /// Именно фабрика, кешировать нельзя: <see cref="ReInitProjectInfo"/> и
    /// <see cref="CreateField"/> подменяют экземпляр <see cref="ProjectInfo"/>, а конструктор
    /// <see cref="CharacterInfo"/> требует, чтобы слои полей были привязаны ровно к тому же
    /// экземпляру. По той же причине вызывать надо после того, как все поля проекта заведены.
    /// </remarks>
    public CharacterInfo GetCharacterInfo(Character character) => GetCharacterInfo(character, ProjectInfo);

    /// <summary>
    /// То же, но поверх явно заданных метаданных проекта.
    /// </summary>
    /// <param name="projectInfo">
    /// Метаданные, к которым привязывается агрегат. Нужны там, где тест меняет настройки проекта
    /// (<c>WithProfileRequirementSettings</c>, <c>WithChangedStatus</c> и подобные): такие методы
    /// возвращают НОВЫЙ экземпляр <see cref="ProjectInfo"/>, а конструктор
    /// <see cref="CharacterInfo"/> требует, чтобы слои полей были привязаны ровно к нему.
    /// </param>
    public CharacterInfo GetCharacterInfo(Character character, ProjectInfo projectInfo)
    {
        var projectId = projectInfo.ProjectId;

        return new CharacterInfo(
            new CharacterIdentification(projectId, character.CharacterId),
            projectInfo,
            character.CharacterName,
            character.ToCharacterTypeInfo(),
            character.HidePlayerForCharacter,
            character.IsActive,
            character.InGame,
            character.AutoCreated,
            new MarkdownString(character.Description?.Contents ?? ""),
            originalCharacterSlotId: CharacterIdentification.FromOptional(projectId, character.OriginalCharacterSlot?.CharacterId),
            [.. character.ParentCharacterGroupIds.Select(id => new CharacterGroupIdentification(projectId, id))],
            FieldLayerContainer.DeserializeFieldLayer(projectInfo, character.JsonData),
            character.PlotElementOrderData,
            [.. character.Claims.Select(claim => GetClaimInfo(claim, projectInfo))],
            ClaimIdentification.FromOptional(projectId, character.ApprovedClaimId),
            character.CreatedAt,
            new UserIdentification(Master.UserId),
            character.UpdatedAt,
            new UserIdentification(Master.UserId));
    }

    private CharacterClaimInfo GetClaimInfo(Claim claim) => GetClaimInfo(claim, ProjectInfo);

    private CharacterClaimInfo GetClaimInfo(Claim claim, ProjectInfo projectInfo)
        => new(
            claim.GetId(),
            new UserInfoHeader(
                new UserIdentification(claim.PlayerUserId),
                new UserDisplayName(new UserFullName(PrefferedName.FromOptional(claim.Player.PrefferedName), null, null, null), new Email(claim.Player.Email)),
                AvatarIdentification.FromOptional(claim.Player.SelectedAvatarId)),
            claim.ClaimStatus,
            claim.ClaimDenialStatus,
            new UserIdentification(claim.ResponsibleMasterUserId),
            claim.CreateDate,
            claim.LastUpdateDateTime,
            claim.MasterAcceptedDate,
            claim.MasterDeclinedDate,
            claim.PlayerDeclinedDate,
            claim.CheckInDate,
            claim.LastPlayerCommentAt,
            claim.LastMasterCommentAt,
            ToUserIdentification(claim.LastMasterCommentBy_Id),
            claim.LastVisibleMasterCommentAt,
            ToUserIdentification(claim.LastVisibleMasterCommentBy_Id),
            new CommentDiscussionId(claim.CommentDiscussionId),
            new ClaimFinanceInfo(
                FixedFee: claim.CurrentFee,
                PreferentialFeeUser: claim.PreferentialFeeUser,
                // Те же правила, что у боевого CharacterInfoMapper: иначе домен и EF разойдутся на моке.
                FeePaid: claim.ApprovedFinanceOperations.Sum(fo => fo.MoneyAmount),
                AccommodationFee: claim.AccommodationRequest is { } feeGroup
                    ? projectInfo.AccommodationSettings.GetTypeById(
                        new AccommodationTypeIdentification(projectInfo.ProjectId, feeGroup.AccommodationTypeId)).Cost
                    : 0,
                OperationsRequireModeration: claim.FinanceOperations.Any(fo => fo.RequireModeration)),
            // Тип и группа — из EF-группы заявки, как их отдал бы маппер (ADR022).
            AccommodationTypeId: claim.AccommodationRequest is { } group
                ? new AccommodationTypeIdentification(projectInfo.ProjectId, group.AccommodationTypeId)
                : null,
            AccommodationGroupId: claim.AccommodationRequest is { } request
                ? AccommodationGroupIdentification.From(new AccommodationRequestIdentification(projectInfo.ProjectId, request.Id))
                : AccommodationGroupIdentification.From(claim.GetId()),
            PlayerAllowedSensitiveData: claim.PlayerAllowedSenstiveData,
            FieldLayerContainer.DeserializeFieldLayer(projectInfo, claim.JsonData));

    // Как в боевом CharacterInfoMapper: FK-колонка заявки — в UserIdentification или null.
    private static UserIdentification? ToUserIdentification(int? userId)
        => userId is { } id ? new UserIdentification(id) : null;

    public Claim CreateClaim(Character mockCharacter, User mockUser)
    {
        var claim = new Claim
        {
            ClaimId = Project.Claims.GetNextId(),
            Project = Project,
            Character = mockCharacter,
            CharacterId = mockCharacter.CharacterId,
            Player = mockUser,
            PlayerUserId = mockUser.UserId,
            ResponsibleMasterUser = Master,
            ResponsibleMasterUserId = Master.UserId,
            // Даты заявки проставляются так же, как в ClaimServiceImpl.AddClaimFromUser. Без этого
            // здесь оставался бы DateTime.MinValue, а он не переводится в DateTimeOffset локальной
            // зоны — гриды на такой заявке падают там, где в бою всё в порядке.
            CreateDate = DateTime.UtcNow,
            LastUpdateDateTime = DateTime.UtcNow,
            // Дискуссия создаётся вместе с заявкой — так же, как в ClaimServiceImpl.AddClaimFromUser.
            // CommentDiscussionId = -1 — это состояние "ещё не сохранено в БД", ровно как в бою до SaveChanges.
            CommentDiscussion = new CommentDiscussion()
            {
                CommentDiscussionId = -1,
                ProjectId = Project.ProjectId,
                Comments = [],
            },
            FinanceOperations = [],
            RecurrentPayments = [],
        };
        claim.CommentDiscussion.Project = Project;
        mockCharacter.Claims.Add(claim);
        Project.Claims.Add(claim);
        mockUser.Claims.Add(claim);
        return claim;
    }

    /// <summary>
    /// Добавляет комментарий в дискуссию заявки — минимальный аналог того, что делает
    /// <c>CommentHelper.CreateCommentForDiscussion</c>, но без проверок прав.
    /// </summary>
    /// <remarks>
    /// Автор — всегда <see cref="Master"/>: комментарий, скрытый от игрока, мастерский по
    /// определению, а видимый мастерский — самый частый случай в тестах (ответ, сокрытие).
    /// </remarks>
    public Comment CreateComment(Claim claim, string text, bool isVisibleToPlayer = true, CommentExtraAction? extraAction = null)
    {
        var author = Master;
        var comment = new Comment
        {
            CommentId = claim.CommentDiscussion.Comments.GetNextId(),
            ProjectId = claim.CommentDiscussion.ProjectId,
            Project = Project,
            CommentDiscussionId = claim.CommentDiscussion.CommentDiscussionId,
            Discussion = claim.CommentDiscussion,
            Author = author,
            AuthorUserId = author.UserId,
            CommentText = new CommentText { Text = new MarkdownDbValue(text) },
            IsCommentByPlayer = author.UserId == claim.PlayerUserId,
            IsVisibleToPlayer = isVisibleToPlayer,
            ExtraAction = extraAction,
            CreatedAt = DateTime.UtcNow,
            LastEditTime = DateTime.UtcNow,
        };
        claim.CommentDiscussion.Comments.Add(comment);
        return comment;
    }

    /// <summary>
    /// Наличный тип оплаты, привязанный к мастеру. Нужен операциям, которые принимают деньги на
    /// месте, — прежде всего регистрации на игре.
    /// </summary>
    public PaymentType CreateCashPaymentType(User? user = null)
    {
        var owner = user ?? Master;
        var paymentType = new PaymentType(PaymentTypeKind.Cash, Project.ProjectId, owner.UserId)
        {
            // Не GetNextId(): у PaymentType реализация IOrderableEntity.Id возвращает ProjectId.
            PaymentTypeId = Project.PaymentTypes.Count + 1,
            Project = Project,
            User = owner,
            Operations = [],
        };
        Project.PaymentTypes.Add(paymentType);
        ReInitProjectInfo();
        return paymentType;
    }

    /// <summary>
    /// Типы поселения проекта — навигация <see cref="DataModel.Project"/>, из неё же собираются
    /// настройки проживания в <see cref="ProjectInfo"/> (ADR015).
    /// </summary>
    public ICollection<ProjectAccommodationType> AccommodationTypes => Project.ProjectAccommodationTypes;

    /// <summary>Категории комнат проекта (ADR020).</summary>
    public ICollection<ProjectRoomCategory> RoomCategories => Project.ProjectRoomCategories;

    /// <summary>Категория комнат — пул, из которого селятся типы проживания (ADR020).</summary>
    public ProjectRoomCategory CreateRoomCategory(string name = "Категория")
    {
        var category = new ProjectRoomCategory
        {
            // Номера с запасом, чтобы в тестах id категории не совпадал с id типа случайно:
            // иначе тест прошёл бы и на коде, путающем одно с другим.
            Id = RoomCategories.Select(c => c.Id).DefaultIfEmpty(100).Max() + 1,
            Project = Project,
            ProjectId = Project.ProjectId,
            Name = name,
            Rooms = [],
            AccommodationTypes = [],
        };
        RoomCategories.Add(category);
        return category;
    }

    /// <summary>
    /// Тип поселения проекта (палатка, домик, номер…). Без <paramref name="roomCategory"/>
    /// получает собственную категорию комнат с тем же именем.
    /// </summary>
    public ProjectAccommodationType CreateAccommodationType(
        string name = "Палатка",
        int capacity = 4,
        int cost = 0,
        bool isPlayerSelectable = true,
        bool isInfinite = false,
        ProjectRoomCategory? roomCategory = null)
    {
        roomCategory ??= CreateRoomCategory(name);
        var accommodationType = new ProjectAccommodationType
        {
            Id = AccommodationTypes.Count + 1,
            Project = Project,
            ProjectId = Project.ProjectId,
            Name = name,
            Capacity = capacity,
            Cost = cost,
            IsPlayerSelectable = isPlayerSelectable,
            IsInfinite = isInfinite,
            RoomCategory = roomCategory,
            RoomCategoryId = roomCategory.Id,
            Desirous = [],
        };
        roomCategory.AccommodationTypes.Add(accommodationType);
        AccommodationTypes.Add(accommodationType);
        // ReInitProjectInfo намеренно не зовём: он подменяет экземпляр ProjectInfo, а тесты
        // поселения создают типы уже после того, как заведены поля и персонажи, привязанные
        // к текущему экземпляру. Кому нужны свежие метаданные — зовёт ReInitProjectInfo сам.
        return accommodationType;
    }

    /// <summary>Заявки на поселение проекта — как их видел бы <c>DbSet</c>.</summary>
    public List<AccommodationRequest> AccommodationRequests { get; } = [];

    /// <summary>
    /// Заявка на поселение выбранного типа, в которой живут перечисленные заявки игроков.
    /// </summary>
    public AccommodationRequest CreateAccommodationRequest(
        ProjectAccommodationType accommodationType,
        params Claim[] subjects)
    {
        var request = new AccommodationRequest
        {
            Id = AccommodationRequests.Count + 1,
            Project = Project,
            ProjectId = Project.ProjectId,
            AccommodationType = accommodationType,
            AccommodationTypeId = accommodationType.Id,
            IsAccepted = InviteState.Accepted,
            Subjects = [.. subjects],
        };
        accommodationType.Desirous.Add(request);

        foreach (var claim in subjects)
        {
            claim.AccommodationRequest = request;
            claim.AccommodationRequest_Id = request.Id;
        }

        AccommodationRequests.Add(request);
        return request;
    }

    /// <summary>Комнаты проекта — как их видел бы <c>DbSet</c>.</summary>
    public List<ProjectAccommodation> Rooms { get; } = [];

    /// <summary>Комната, в которую расселена заявка на поселение.</summary>
    public ProjectAccommodation CreateRoom(AccommodationRequest request, string name = "Комната")
    {
        var room = CreateEmptyRoom(request.AccommodationType, name);
        room.Inhabitants.Add(request);
        request.Accommodation = room;
        request.AccommodationId = room.Id;
        return room;
    }

    /// <summary>Пустая комната в категории выбранного типа поселения.</summary>
    public ProjectAccommodation CreateEmptyRoom(ProjectAccommodationType accommodationType, string name = "Комната")
    {
        var category = accommodationType.RoomCategory;
        var room = new ProjectAccommodation
        {
            Id = Rooms.Count + 1,
            Name = name,
            Project = Project,
            ProjectId = Project.ProjectId,
            RoomCategory = category,
            RoomCategoryId = category.Id,
            Inhabitants = [],
        };
        category.Rooms.Add(room);
        Rooms.Add(room);
        return room;
    }

    /// <summary>
    /// Приглашения к совместному проживанию. Отдельная коллекция по той же причине, что и
    /// <see cref="AccommodationTypes"/>: write-хэндл грузит их отдельным запросом.
    /// </summary>
    public List<AccommodationInvite> AccommodationInvites { get; } = [];

    /// <summary>Неотвеченное приглашение одной заявки другой.</summary>
    public AccommodationInvite CreateAccommodationInvite(Claim from, Claim to)
    {
        var invite = new AccommodationInvite
        {
            Id = AccommodationInvites.Count + 1,
            Project = Project,
            ProjectId = Project.ProjectId,
            From = from,
            FromClaimId = from.ClaimId,
            To = to,
            ToClaimId = to.ClaimId,
            IsAccepted = InviteState.Unanswered,
        };
        AccommodationInvites.Add(invite);
        return invite;
    }

    public Claim CreateApprovedClaim(Character character, User player)
    {
        var claim = CreateClaim(character, player);
        claim.ClaimStatus = ClaimStatus.Approved;
        character.ApprovedClaim = claim;
        character.ApprovedClaimId = claim.ClaimId;
        return claim;
    }

    public Claim CreateCheckedInClaim(Character character, User player)
    {
        var claim = CreateClaim(character, player);
        claim.ClaimStatus = ClaimStatus.CheckedIn;
        character.ApprovedClaim = claim;
        character.ApprovedClaimId = claim.ClaimId;
        return claim;
    }

    public ProjectFieldInfo CreateConditionalHeader(CharacterGroup characterGroup)
    {
        return CreateField("", canPlayerEdit: true, showOnUnApprovedClaims: true, availForIds: [new(ProjectInfo.ProjectId, characterGroup.CharacterGroupId)], fieldType: ProjectFieldType.Header);
    }

    public ProjectFieldInfo CreateConditionalField()
    {
        return CreateField("", canPlayerEdit: true, showOnUnApprovedClaims: true, availForIds: [new(ProjectInfo.ProjectId, Group.CharacterGroupId)]);
    }

    public static void AssignFieldValues(IFieldContainter mockCharacter, params FieldWithValue[] fieldWithValues) => mockCharacter.JsonData = fieldWithValues.SerializeFields();

    public static void AddCharToGroup(DataModel.Character character, DataModel.CharacterGroup group) => character.ParentCharacterGroupIds = [.. character.ParentCharacterGroupIds.Union([group.CharacterGroupId])];
}
