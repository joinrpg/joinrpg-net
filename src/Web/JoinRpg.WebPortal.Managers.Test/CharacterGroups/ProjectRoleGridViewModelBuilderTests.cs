using System.Text.Json;
using JoinRpg.Common.PrimitiveTypes.Users;
using JoinRpg.Common.WebComponents;
using JoinRpg.DataModel;
using JoinRpg.DataModel.Mocks;
using JoinRpg.DataModel.Users;
using JoinRpg.Domain;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.DomainTypes.Users;
using JoinRpg.Web.CharacterGroups.ProjectRoleGrid;
using JoinRpg.Web.ProjectCommon;
using JoinRpg.WebPortal.Managers.CharacterGroups;
using ProjectRolesList = JoinRpg.DomainTypes.ProjectMetadata.ProjectRolesList;

namespace JoinRpg.WebPortal.Managers.Test.CharacterGroups;

public class ProjectRoleGridViewModelBuilderTests
{
    private readonly MockedProject _mock = new();

    private ProjectRolesList Config(
        PlayerColumnMode contacts = PlayerColumnMode.NameOnly,
        ProjectRolesListVisibilityMode groups = ProjectRolesListVisibilityMode.None,
        IReadOnlyList<ProjectFieldIdentification>? fields = null,
        RolesGridGroupsViewMode groupsViewMode = RolesGridGroupsViewMode.None,
        PlayerAvatarMode avatar = PlayerAvatarMode.None)
        => new(
            new ProjectRolesListIdentification(_mock.ProjectInfo.ProjectId, 1),
            "Сетка",
            CharacterGroupId: null,
            PublicMode: false,
            fields ?? [],
            contacts,
            groups,
            GroupsViewMode: groupsViewMode,
            ShowRolesFilter: ShowRolesFilter.All,
            PlayerAvatar: avatar);

    private ProjectRoleGridViewModel BuildGrid(
        ProjectRolesList config,
        IReadOnlyCollection<Character> characters,
        bool canEditGroups = false,
        bool canEditRoles = false,
        bool canViewPrivate = true,
        bool excludeSpecialGroups = false,
        IReadOnlyDictionary<UserIdentification, UserInfoHeader>? fieldUsers = null)
    {
        var rootId = _mock.ProjectInfo.GroupTree.RootGroupId;
        var orderedGroups = _mock.ProjectInfo.GroupTree.GetChildGroupsIncludingThis(rootId)
            .Where(g => !excludeSpecialGroups || !g.IsSpecial)
            .ToList();
        // Как в сервисе: непубличных отсекаем по тому же признаку, что и он.
        var characterInfos = characters.Select(_mock.GetCharacterInfo).ToList();
        var visibleCharacters = canViewPrivate
            ? characterInfos
            : characterInfos.Where(c => c.CharacterTypeInfo.IsNamePublic).ToList();
        var charactersByGroup = visibleCharacters
            .SelectMany(c => c.DirectGroupIds.Select(g => (group: g, character: c)))
            .ToLookup(x => x.group, x => x.character);

        // Профиль игрока агрегат персонажа не несёт (ADR013) — сервис грузит его отдельно,
        // вместе с утверждённой заявкой (ADR021), поэтому тут собираем его из тех же данных мока.
        var players = _mock.Project.Claims
            .Select(claim => claim.Player)
            .Distinct()
            .Select(player => player.GetUserInfo())
            .ToDictionary(player => player.UserId);
        var approvedClaims = characterInfos
            .Where(c => c.ApprovedClaim is not null)
            .ToDictionary(
                c => c.Id,
                c => new ClaimInfo(new ClaimInCharacter(c, c.ApprovedClaim!), players[c.ApprovedClaim!.PlayerId]));

        var grid = ProjectRoleGridViewModelBuilder.Build(
            config, canEditGroups, canEditRoles, canViewPrivate, excludeSpecialGroups,
            orderedGroups, charactersByGroup,
            new Dictionary<CharacterGroupIdentification, CharacterGroupFullInfo>(),
            approvedClaims,
            fieldUsers ?? new Dictionary<UserIdentification, UserInfoHeader>(),
            _mock.ProjectInfo,
            new FakeAvatarUriResolver());

        // Сетка едет в остров по JSON, поэтому все тесты ниже проверяют утверждения на модели,
        // вернувшейся с «того конца провода», а не на результате билдера. Именно этой проверки
        // не хватало, когда на прод уехал sentinel UserIdentification(-1) — см. JsonRoundTrip.
        return JsonRoundTrip.Ensure(grid);
    }

    [Fact]
    public void Build_NoExtraColumns_OnlyCharacter()
    {
        var character = _mock.CreateCharacter("Вася");

        var result = BuildGrid(Config(), [character]);

        result.HasGroupsColumn.ShouldBeFalse();
        result.FieldColumnNames.ShouldBeEmpty();
        var row = result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>();
        row.Character.Character.CharacterId.ShouldBe(character.GetId());
        row.Character.Character.Name.ShouldBe("Вася");
        row.Player.ShouldNotBeNull();
        row.Groups.ShouldBeNull();
    }

    [Fact]
    public void Build_PlayerColumn_NoClaim_ShowsNoPlayer()
    {
        var character = _mock.CreateCharacter("Вася");

        var result = BuildGrid(Config(contacts: PlayerColumnMode.All), [character]);

        var row = result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>();
        row.Player.ShouldNotBeNull();
        row.Player.ApplyStatus.BusyStatus.ShouldBe(CharacterBusyStatusView.Vacancy);
        row.Player.Link.ShouldBeNull();
        row.Player.Contacts.ShouldBeNull();
    }

    [Fact]
    public void Build_Npc_ShowsNpcStatus()
    {
        var character = _mock.CreateCharacter("Страж");
        character.CharacterType = CharacterType.NonPlayer;

        var result = BuildGrid(Config(contacts: PlayerColumnMode.All), [character]);

        result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>()
            .Player!.ApplyStatus.BusyStatus.ShouldBe(CharacterBusyStatusView.Npc);
    }

    [Fact]
    public void Build_AllMode_IncludesContactsWithTelegramLink()
    {
        var character = _mock.CreateCharacter("Вася");
        _mock.Player.Extra = new UserExtra
        {
            Vk = "id7788",
            Telegram = "vasya_tg",
            Livejournal = "vasya_lj",
            SocialNetworksAccess = ContactsAccessType.OnlyForMasters, // в All — игнорируется
        };
        // Канонический TelegramSocialLink требует числового Id из привязанного telegram-логина.
        _mock.Player.ExternalLogins.Add(new UserExternalLogin
        {
            Provider = UserExternalLogin.TelegramProvider,
            Key = "12345",
        });
        _mock.CreateApprovedClaim(character, _mock.Player);

        var result = BuildGrid(Config(contacts: PlayerColumnMode.All), [character]);

        var player = result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>()
            .Player.ShouldNotBeNull();
        player.Link.ShouldNotBeNull().DisplayName.ShouldBe("Player");
        var contacts = player.Contacts.ShouldNotBeNull();
        contacts.Email!.Value.ShouldBe("player@example.com");
        contacts.Vk!.Id.ShouldBe(7788);
        contacts.LiveJournal!.Value.ShouldBe("vasya_lj");
        // Канонический TelegramSocialLink: числовой Id из логина + @username из профиля.
        contacts.Telegram!.Id.ShouldBe(12345);
        contacts.Telegram.PrettyName!.Value.ShouldBe("vasya_tg");
    }

    [Fact]
    public void Build_AllMode_TelegramWithoutExternalLoginIsNotVerified()
    {
        var character = _mock.CreateCharacter("Вася");
        _mock.Player.Extra = new UserExtra
        {
            Telegram = "vasya_tg",
            SocialNetworksAccess = ContactsAccessType.OnlyForMasters, // в All — игнорируется
        };
        // ExternalLogin не привязан — только legacy-имя из профиля.
        _mock.CreateApprovedClaim(character, _mock.Player);

        var result = BuildGrid(Config(contacts: PlayerColumnMode.All), [character]);

        var contacts = result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>()
            .Player!.Contacts.ShouldNotBeNull();
        contacts.Telegram.ShouldNotBeNull();
        contacts.Telegram.PrettyName!.Value.ShouldBe("vasya_tg");
        contacts.Telegram.IsVerified.ShouldBeFalse();
    }

    [Fact]
    public void Build_NameOnly_ShowsPlayerWithoutContacts()
    {
        var character = _mock.CreateCharacter("Вася");
        _mock.Player.Extra = new UserExtra { SocialNetworksAccess = ContactsAccessType.Public };
        _mock.CreateApprovedClaim(character, _mock.Player);

        var result = BuildGrid(Config(contacts: PlayerColumnMode.NameOnly), [character]);

        result.HasPlayerColumn.ShouldBeTrue();
        var player = result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>()
            .Player.ShouldNotBeNull();
        player.Link.ShouldNotBeNull().DisplayName.ShouldBe("Player");
        player.Contacts.ShouldBeNull();
    }

    [Theory]
    [InlineData(RolesGridGroupsViewMode.None)]
    [InlineData(RolesGridGroupsViewMode.Tree)]
    public void Build_PlayerColumnNone_NoPlayerColumnAndNoPlayerData(RolesGridGroupsViewMode groupsViewMode)
    {
        // Сетка мероприятий со своим полем «Ведущий»: колонки «Игрок» нет, а с ней и кнопки «Заявиться» —
        // данные игрока на клиент не уходят вовсе.
        var character = _mock.CreateCharacter("Вася");
        _mock.CreateApprovedClaim(character, _mock.Player);

        var result = BuildGrid(Config(contacts: PlayerColumnMode.None, groupsViewMode: groupsViewMode), [character]);

        result.HasPlayerColumn.ShouldBeFalse();
        result.Rows.OfType<ProjectRoleGridCharacterRowViewModel>().ShouldHaveSingleItem().Player.ShouldBeNull();
    }

    [Fact]
    public void Build_PublicOnly_HidesContactsUnlessPlayerAllowed()
    {
        var character = _mock.CreateCharacter("Вася");
        _mock.Player.Extra = new UserExtra { SocialNetworksAccess = ContactsAccessType.OnlyForMasters };
        _mock.CreateApprovedClaim(character, _mock.Player);

        var result = BuildGrid(Config(contacts: PlayerColumnMode.PublicOnly), [character]);

        var player = result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>()
            .Player.ShouldNotBeNull();
        player.Link.ShouldNotBeNull().DisplayName.ShouldBe("Player");
        player.Contacts.ShouldBeNull();
    }

    [Fact]
    public void Build_PublicOnly_ShowsContactsWhenPlayerAllowed()
    {
        var character = _mock.CreateCharacter("Вася");
        _mock.Player.Extra = new UserExtra { Vk = "id4455", SocialNetworksAccess = ContactsAccessType.Public };
        _mock.CreateApprovedClaim(character, _mock.Player);

        var result = BuildGrid(Config(contacts: PlayerColumnMode.PublicOnly), [character]);

        result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>()
            .Player!.Contacts.ShouldNotBeNull().Vk.ShouldNotBeNull();
    }

    [Fact]
    public void Build_PublicOnly_PlayerHasNoContacts_ContactsNull()
    {
        // Игрок открыл контакты, но ни одной соцсети не указал, а email в PublicOnly не показываем —
        // показывать нечего. Пустой UserContacts превращался в ячейке в «Димон ()».
        var character = _mock.CreateCharacter("Вася");
        _mock.Player.Extra = new UserExtra { SocialNetworksAccess = ContactsAccessType.Public };
        _mock.CreateApprovedClaim(character, _mock.Player);

        var result = BuildGrid(Config(contacts: PlayerColumnMode.PublicOnly), [character]);

        var player = result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>()
            .Player.ShouldNotBeNull();
        player.Link.ShouldNotBeNull().DisplayName.ShouldBe("Player");
        player.Contacts.ShouldBeNull();
    }

    [Fact]
    public void Build_PublicOnly_HidesEmail()
    {
        var character = _mock.CreateCharacter("Вася");
        _mock.Player.Extra = new UserExtra
        {
            Vk = "id4455",
            Telegram = "vasya_tg",
            Livejournal = "vasya_lj",
            SocialNetworksAccess = ContactsAccessType.Public,
        };
        _mock.Player.ExternalLogins.Add(new UserExternalLogin
        {
            Provider = UserExternalLogin.TelegramProvider,
            Key = "12345",
        });
        _mock.CreateApprovedClaim(character, _mock.Player);

        var result = BuildGrid(Config(contacts: PlayerColumnMode.PublicOnly), [character]);

        var contacts = result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>()
            .Player!.Contacts.ShouldNotBeNull();
        contacts.Email.ShouldBeNull();
        contacts.Vk.ShouldNotBeNull();
        contacts.Telegram.ShouldNotBeNull();
        contacts.LiveJournal.ShouldNotBeNull();
    }

    [Fact]
    public void Build_ArchivedProject_NeverShowsContacts()
    {
        var character = _mock.CreateCharacter("Вася");
        _mock.Player.Extra = new UserExtra { SocialNetworksAccess = ContactsAccessType.Public };
        _mock.CreateApprovedClaim(character, _mock.Player);

        _mock.Project.Active = false;
        _mock.Project.IsAcceptingClaims = false;
        _mock.ReInitProjectInfo();
        _mock.ProjectInfo.ProjectStatus.ShouldBe(ProjectLifecycleStatus.Archived);

        var result = BuildGrid(Config(contacts: PlayerColumnMode.All), [character]);

        result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>()
            .Player!.Contacts.ShouldBeNull();
    }

    [Fact]
    public void Build_Fields_MapNamesAndValues()
    {
        var character = _mock.CreateCharacter("Вася");
        var field = _mock.PublicFieldInfo;

        var result = BuildGrid(Config(fields: [field.Id]), [character]);

        result.FieldColumnNames.ShouldBe([field.Name]);
        result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>()
            .FieldValues.Count.ShouldBe(1);
    }

    [Fact]
    public void Build_DeletedField_ColumnStaysAndWarningForMaster()
    {
        // #6407: выключенное поле остаётся колонкой, пока его не уберут из настроек, но мастер должен об этом узнать.
        var character = _mock.CreateCharacter("Вася");
        var deleted = _mock.AddField(f =>
        {
            f.FieldName = "Удалённое";
            f.FieldBoundTo = FieldBoundTo.Character;
            f.IsActive = false;
        });
        // Не PublicFieldInfo: поля, созданные без сущности, пропадают при пересборке метаданных в AddField.
        var field = _mock.AddField(f =>
        {
            f.FieldName = "Живое";
            f.FieldBoundTo = FieldBoundTo.Character;
        });

        var result = BuildGrid(Config(fields: [deleted.Id, field.Id]), [character]);

        result.FieldColumnNames.ShouldBe(["Удалённое", field.Name]);
        result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>()
            .FieldValues.Count.ShouldBe(2);
        result.DeletedFieldNames.ShouldBe(["Удалённое"]);
    }

    [Fact]
    public void Build_DeletedField_NoWarningForNonMaster()
    {
        var character = _mock.CreateCharacter("Вася");
        var deleted = _mock.AddField(f => f.IsActive = false);

        var result = BuildGrid(Config(fields: [deleted.Id]), [character], canViewPrivate: false);

        result.FieldColumnNames.ShouldHaveSingleItem();
        result.DeletedFieldNames.ShouldNotBeNull().ShouldBeEmpty();
    }

    [Fact]
    public void Build_PermanentlyDeletedField_DoesNotFail()
    {
        // #6407: поле, которое ни разу не заполняли, удалялось из БД насовсем — сетка падала с 500.
        // Теперь поле из сетки помечается использованным, но в старых сетках такие ссылки остались.
        var character = _mock.CreateCharacter("Вася");
        var missing = new ProjectFieldIdentification(_mock.ProjectInfo.ProjectId, 100500);

        var result = BuildGrid(Config(fields: [missing]), [character]);

        result.FieldColumnNames.ShouldBeEmpty();
        // Колонки нет — и предупреждать «продолжает показываться» не о чем.
        result.DeletedFieldNames.ShouldNotBeNull().ShouldBeEmpty();
    }

    [Fact]
    public void Build_UserLinkField_ShowsUsersNotRawIds()
    {
        // ADR017: значение поля — id через запятую, DisplayString отдаёт их как есть.
        // Сетка раньше показывала именно его — в ячейке была только цифра.
        var field = _mock.CreateField("Кураторы", fieldType: ProjectFieldType.MultiUserLink);
        var character = _mock.CreateCharacter("Вася");
        MockedProject.AssignFieldValues(character, new FieldWithValue(field, "7,8"));
        var curator = new UserInfoHeader(new UserIdentification(7), new UserDisplayName("Куратор", null), Avatar: null);

        var result = BuildGrid(
            Config(fields: [field.Id]),
            [character],
            fieldUsers: new Dictionary<UserIdentification, UserInfoHeader> { [curator.UserId] = curator });

        var value = result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>()
            .FieldValues.ShouldHaveSingleItem();
        value.HasValue.ShouldBeTrue();
        // Пользователя 8 нет в словаре — удалён: ссылки нет, но запись не пропадает.
        value.UserLinks.ShouldNotBeNull().ShouldBe([new UserLinkViewModel(curator), UserLinkViewModel.Deleted]);
    }

    [Fact]
    public void Build_EditFlags_FlowToViewModelIndependently()
    {
        var character = _mock.CreateCharacter("Вася");

        var result = BuildGrid(Config(), [character], canEditGroups: true);

        result.CanEditGroups.ShouldBeTrue();
        result.CanEditRoles.ShouldBeFalse();
        result.RolesListId.ShouldBe(Config().ProjectRolesListId);
    }

    [Fact]
    public void Build_PlayerCharacter_IsAvailable()
    {
        var character = _mock.CreateCharacter("Вася");

        var result = BuildGrid(Config(), [character]);

        result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>()
            .Player!.ApplyStatus.BusyStatus.ShouldBe(CharacterBusyStatusView.Vacancy);
    }

    [Fact]
    public void Build_Npc_IsNotAvailable()
    {
        var character = _mock.CreateCharacter("Страж");
        character.CharacterType = CharacterType.NonPlayer;

        var result = BuildGrid(Config(), [character]);

        result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>()
            .Player!.ApplyStatus.BusyStatus.ShouldBe(CharacterBusyStatusView.Npc);
    }

    [Fact]
    public void Build_HotCharacter_IsHotInApplyStatus()
    {
        var character = _mock.CreateCharacter("Горячий");
        character.IsHot = true;

        var result = BuildGrid(Config(), [character]);

        var row = result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>();
        row.Player!.ApplyStatus.BusyStatus.ShouldBe(CharacterBusyStatusView.HotVacancy);
        row.Player.ApplyStatus.IsHot.ShouldBeTrue();
    }

    [Fact]
    public void Build_DiscussedCharacter_IsAvailable()
    {
        var character = _mock.CreateCharacter("Обсуждаемый");
        _mock.CreateClaim(character, _mock.Player);

        var result = BuildGrid(Config(), [character]);

        var row = result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>();
        row.Player!.ApplyStatus.BusyStatus.ShouldBe(CharacterBusyStatusView.Discussed);
        row.Player.ApplyStatus.IsAvailable.ShouldBeTrue();
    }

    /// <summary>
    /// Доступность считают доменные правила, а не <c>BusyStatus</c>: он про состояние персонажа и
    /// статуса проекта не знает, из-за чего в закрытом проекте кнопка «Заявиться» показывалась и
    /// вела на форму, где заявку подать нельзя (issue #4766).
    /// </summary>
    [Fact]
    public void Build_ClaimsClosed_CharacterIsNotAvailable()
    {
        var character = _mock.CreateCharacter("Вася");
        _mock.Project.IsAcceptingClaims = false;
        _mock.ReInitProjectInfo();
        _mock.ProjectInfo.ProjectStatus.ShouldBe(ProjectLifecycleStatus.ActiveClaimsClosed);

        var result = BuildGrid(Config(), [character]);

        var row = result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>();
        row.Player!.ApplyStatus.IsAvailable.ShouldBeFalse();
        // BusyStatus сознательно остался прежним — он описывает персонажа, а не проект.
        row.Player.ApplyStatus.BusyStatus.ShouldBe(CharacterBusyStatusView.Vacancy);
    }

    [Fact]
    public void Build_ArchivedProject_CharacterIsNotAvailable()
    {
        var character = _mock.CreateCharacter("Вася");
        _mock.Project.Active = false;
        _mock.Project.IsAcceptingClaims = false;
        _mock.ReInitProjectInfo();
        _mock.ProjectInfo.ProjectStatus.ShouldBe(ProjectLifecycleStatus.Archived);

        var result = BuildGrid(Config(), [character]);

        result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>()
            .Player!.ApplyStatus.IsAvailable.ShouldBeFalse();
    }

    /// <summary>
    /// Большая кнопка «Заявиться» у заголовка ведёт на шаблон по умолчанию — без шаблона её нет (#5319).
    /// </summary>
    [Fact]
    public void Build_NoDefaultTemplate_NoDefaultClaimButton()
    {
        var result = BuildGrid(Config(), [_mock.CreateCharacter("Вася")]);

        result.DefaultClaimProjectStatus.ShouldBeNull();
    }

    [Theory]
    [InlineData(true, ProjectLifecycleStatus.ActiveClaimsOpen)]
    // При закрытом приёме кнопка остаётся, но неактивная — «Заявки закрыты».
    [InlineData(false, ProjectLifecycleStatus.ActiveClaimsClosed)]
    public void Build_DefaultTemplate_DefaultClaimButtonShown(bool isAcceptingClaims, ProjectLifecycleStatus expected)
    {
        var template = _mock.CreateCharacter("Шаблон");
        _mock.Project.Details.DefaultTemplateCharacterId = template.CharacterId;
        _mock.Project.IsAcceptingClaims = isAcceptingClaims;
        _mock.ReInitProjectInfo();

        var result = BuildGrid(Config(), [template]);

        result.DefaultClaimProjectStatus.ShouldBe(expected);
    }

    [Fact]
    public void Build_DefaultTemplate_ArchivedProject_NoDefaultClaimButton()
    {
        var template = _mock.CreateCharacter("Шаблон");
        _mock.Project.Details.DefaultTemplateCharacterId = template.CharacterId;
        _mock.Project.Active = false;
        _mock.Project.IsAcceptingClaims = false;
        _mock.ReInitProjectInfo();

        var result = BuildGrid(Config(), [template]);

        result.DefaultClaimProjectStatus.ShouldBeNull();
    }

    [Fact]
    public void Build_SlotCharacter_SlotCountInApplyStatus()
    {
        var character = _mock.CreateCharacter("Шаблон");
        character.CharacterType = CharacterType.Slot;
        character.CharacterSlotLimit = 5;

        var result = BuildGrid(Config(), [character]);

        var row = result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>();
        row.Player!.ApplyStatus.SlotCount.ShouldBe(5);
        row.Player.ApplyStatus.IsSlot.ShouldBeTrue();
    }

    /// <summary>
    /// Публичный персонаж со скрытым игроком остаётся в сетке и для не-мастера — прячется только
    /// игрок. В <c>CharacterVisibility</c> это <c>PlayerHidden</c>, а не <c>Public</c>, поэтому
    /// такую роль легко случайно вычеркнуть из публичной сетки целиком.
    /// </summary>
    [Fact]
    public void Build_HiddenPlayer_NonMaster_RoleStaysInGrid()
    {
        var character = _mock.CreateCharacter("Вася");
        character.IsPublic = true;
        character.HidePlayerForCharacter = true;
        _mock.CreateApprovedClaim(character, _mock.Player);

        var result = BuildGrid(Config(), [character], canViewPrivate: false);

        var row = result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>();
        row.Character.Character.Name.ShouldBe("Вася");
        // Sentinel «скрыто»: роль занята, но кто её играет — не показываем.
        row.Player!.Link.ShouldBe(UserLinkViewModel.Hidden);
        row.Player.Contacts.ShouldBeNull();
    }

    private const string PlayerAvatarUri = "https://www.gravatar.com/avatar/player";

    private Character CreateCharacterWithPlayerAvatar(bool hidePlayer = false)
    {
        var character = _mock.CreateCharacter("Вася");
        character.IsPublic = true;
        character.HidePlayerForCharacter = hidePlayer;
        _mock.Player.SelectedAvatar = new UserAvatar { UserAvatarId = 5, OriginalUri = PlayerAvatarUri, IsActive = true };
        _mock.CreateApprovedClaim(character, _mock.Player);
        return character;
    }

    [Theory]
    [InlineData(PlayerAvatarMode.Small)]
    [InlineData(PlayerAvatarMode.Large)]
    public void Build_AvatarsOn_PlayerAvatarShown(PlayerAvatarMode mode)
    {
        var character = CreateCharacterWithPlayerAvatar();

        var result = BuildGrid(Config(avatar: mode), [character], canViewPrivate: false);

        result.PlayerAvatar.ShouldBe(mode);
        result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>()
            .Player.ShouldNotBeNull().AvatarUri.ShouldBe(new Uri(PlayerAvatarUri));
    }

    [Fact]
    public void Build_AvatarsOff_NoAvatarUri()
    {
        var character = CreateCharacterWithPlayerAvatar();

        var result = BuildGrid(Config(), [character]);

        result.PlayerAvatar.ShouldBe(PlayerAvatarMode.None);
        result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>()
            .Player.ShouldNotBeNull().AvatarUri.ShouldBeNull();
    }

    // Скрытый игрок не должен выдавать себя аватаркой — по ней его можно узнать.
    [Fact]
    public void Build_AvatarsOn_HiddenPlayer_NonMaster_NoAvatarUri()
    {
        var character = CreateCharacterWithPlayerAvatar(hidePlayer: true);

        var result = BuildGrid(Config(avatar: PlayerAvatarMode.Large), [character], canViewPrivate: false);

        result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>()
            .Player.ShouldNotBeNull().AvatarUri.ShouldBeNull();
    }

    [Fact]
    public void Build_AvatarsOn_HiddenPlayer_Master_AvatarShown()
    {
        var character = CreateCharacterWithPlayerAvatar(hidePlayer: true);

        var result = BuildGrid(Config(avatar: PlayerAvatarMode.Small), [character]);

        result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>()
            .Player.ShouldNotBeNull().AvatarUri.ShouldBe(new Uri(PlayerAvatarUri));
    }

    // Без колонки «Игрок» аватаркам негде стоять — и заглушки тоже не нужны.
    [Fact]
    public void Build_AvatarsOn_NoPlayerColumn_AvatarsOff()
    {
        var character = CreateCharacterWithPlayerAvatar();

        var result = BuildGrid(Config(contacts: PlayerColumnMode.None, avatar: PlayerAvatarMode.Small), [character]);

        result.PlayerAvatar.ShouldBe(PlayerAvatarMode.None);
    }

    [Fact]
    public void Build_ExhaustedSlot_SlotCountIsZero()
    {
        var character = _mock.CreateCharacter("Шаблон");
        character.CharacterType = CharacterType.Slot;
        character.CharacterSlotLimit = 0;

        var result = BuildGrid(Config(), [character]);

        result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>()
            .Player!.ApplyStatus.SlotCount.ShouldBe(0);
    }

    [Fact]
    public void Build_UnlimitedSlot_IsAvailable()
    {
        var character = _mock.CreateCharacter("Шаблон");
        character.CharacterType = CharacterType.Slot;
        character.CharacterSlotLimit = null;

        var result = BuildGrid(Config(), [character]);

        result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>()
            .Player!.ApplyStatus.IsAvailable.ShouldBeTrue();
    }

    [Fact]
    public void Build_GroupsColumn_ListsIntrestingGroups()
    {
        _mock.Group.IsPublic = true;
        // Делаем Group дочерней для root, чтобы попасть в обход DFS
        _mock.Group.ParentCharacterGroupIds = [_mock.Project.CharacterGroups.Single(x => x.IsRoot).CharacterGroupId];
        _mock.ReInitProjectInfo();

        var character = _mock.CreateCharacter("Вася");
        character.ParentCharacterGroupIds = [_mock.Group.CharacterGroupId];

        var resultAll = BuildGrid(Config(groups: ProjectRolesListVisibilityMode.All), [character]);

        var groupsCell = resultAll.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>()
            .Groups.ShouldNotBeNull();
        groupsCell.Groups.ShouldHaveSingleItem().CharacterGroupId.ShouldBe(_mock.Group.GetId());
    }

    [Fact]
    public void Build_PrivateCharacter_NonMaster_RowHidden()
    {
        var character = _mock.CreateCharacter("Тайный");
        character.IsPublic = false;

        var result = BuildGrid(Config(), [character], canViewPrivate: false);

        result.Rows.ShouldBeEmpty();
    }

    [Fact]
    public void Build_PrivateCharacter_Master_RowShownAsPrivate()
    {
        var character = _mock.CreateCharacter("Тайный");
        character.IsPublic = false;

        var result = BuildGrid(Config(), [character]);

        var row = result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>();
        row.Character.Character.Name.ShouldBe("Тайный");
        row.Character.Character.ViewMode.ShouldBe(ViewMode.ShowAsPrivate);
    }

    [Fact]
    public void Build_PlayerHidden_NonMaster_PlayerHiddenButCharacterShown()
    {
        var character = _mock.CreateCharacter("Вася");
        character.IsPublic = true;
        character.HidePlayerForCharacter = true;
        _mock.Player.Extra = new UserExtra { SocialNetworksAccess = ContactsAccessType.Public };
        _mock.CreateApprovedClaim(character, _mock.Player);

        var result = BuildGrid(Config(contacts: PlayerColumnMode.PublicOnly), [character],
            canViewPrivate: false);

        var row = result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>();
        row.Character.Character.Name.ShouldBe("Вася");
        row.Character.Character.ViewMode.ShouldBe(ViewMode.Show);
        var player = row.Player.ShouldNotBeNull();
        // Статус роли остаётся («занята»), несмотря на скрытие игрока.
        player.ApplyStatus.BusyStatus.ShouldBe(CharacterBusyStatusView.HasPlayer);
        // Роль «занята», но игрок скрыт: sentinel-ссылка без реальных данных игрока.
        var link = player.Link.ShouldNotBeNull();
        link.ViewMode.ShouldBe(ViewMode.Hide);
        link.UserId.ShouldBeNull();
        link.DisplayName.ShouldNotBe("Player");
        player.Contacts.ShouldBeNull();
    }

    /// <summary>
    /// Сетка едет на клиент по JSON, поэтому она обязана пережить round-trip. Раньше скрытый
    /// игрок получал sentinel UserId(-1), а парсер типизированных id не принимает
    /// неположительные значения — остров падал на десериализации и вис на «Идет загрузка...».
    /// </summary>
    [Fact]
    public void Build_PlayerHidden_SurvivesJsonRoundTrip()
    {
        var character = _mock.CreateCharacter("Вася");
        character.IsPublic = true;
        character.HidePlayerForCharacter = true;
        _mock.CreateApprovedClaim(character, _mock.Player);

        var result = BuildGrid(Config(), [character], canViewPrivate: false);

        var json = JsonSerializer.Serialize(result);
        var restored = JsonSerializer.Deserialize<ProjectRoleGridViewModel>(json).ShouldNotBeNull();

        var link = restored.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>()
            .Player.ShouldNotBeNull().Link.ShouldNotBeNull();
        link.ViewMode.ShouldBe(ViewMode.Hide);
        link.UserId.ShouldBeNull();
    }

    [Fact]
    public void Build_PlayerHidden_Master_PlayerShownAsPrivate()
    {
        var character = _mock.CreateCharacter("Вася");
        character.IsPublic = true;
        character.HidePlayerForCharacter = true;
        _mock.CreateApprovedClaim(character, _mock.Player);

        var result = BuildGrid(Config(contacts: PlayerColumnMode.All), [character]);

        var link = result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>()
            .Player.ShouldNotBeNull().Link.ShouldNotBeNull();
        link.ViewMode.ShouldBe(ViewMode.ShowAsPrivate);
        link.DisplayName.ShouldBe("Player");
    }

    [Fact]
    public void Build_PublicCharacter_NonMaster_RowShown()
    {
        var character = _mock.CreateCharacter("Вася");
        character.IsPublic = true;
        _mock.CreateApprovedClaim(character, _mock.Player);

        var result = BuildGrid(Config(), [character], canViewPrivate: false);

        var row = result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>();
        row.Character.Character.ViewMode.ShouldBe(ViewMode.Show);
        row.Player.ShouldNotBeNull().Link.ShouldNotBeNull();
    }

    [Fact]
    public void Build_CanEditRoles_CharacterLinkCanEdit()
    {
        var character = _mock.CreateCharacter("Вася");

        var result = BuildGrid(Config(), [character], canEditRoles: true);

        result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>()
            .Character.CanEdit.ShouldBeTrue();
    }

    [Fact]
    public void Build_OnlyCanEditGroups_CharacterLinkCannotEdit()
    {
        // Заблокированный проект: группы править можно, персонажей — нет (ADR023, #5655).
        var character = _mock.CreateCharacter("Вася");

        var result = BuildGrid(Config(), [character], canEditGroups: true);

        result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>()
            .Character.CanEdit.ShouldBeFalse();
    }

    [Fact]
    public void Build_NoEditRights_CharacterLinkCannotEdit()
    {
        var character = _mock.CreateCharacter("Вася");

        var result = BuildGrid(Config(), [character]);

        result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>()
            .Character.CanEdit.ShouldBeFalse();
    }

    [Fact]
    public void Build_ApprovedClaim_Master_ClaimIdSet()
    {
        var character = _mock.CreateCharacter("Вася");
        var claim = _mock.CreateApprovedClaim(character, _mock.Player);

        var result = BuildGrid(Config(), [character]);

        var approvedClaimId = result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>()
            .Character.ClaimId.ShouldNotBeNull();
        approvedClaimId.ClaimId.ShouldBe(claim.ClaimId);
    }

    [Fact]
    public void Build_NoApprovedClaim_ClaimIdNull()
    {
        var character = _mock.CreateCharacter("Вася");

        var result = BuildGrid(Config(), [character]);

        result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>()
            .Character.ClaimId.ShouldBeNull();
    }

    [Fact]
    public void Build_ApprovedClaim_NonMaster_ClaimIdNull()
    {
        var character = _mock.CreateCharacter("Вася");
        character.IsPublic = true;
        _mock.CreateApprovedClaim(character, _mock.Player);

        var result = BuildGrid(Config(), [character], canViewPrivate: false);

        result.Rows.ShouldHaveSingleItem().ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>()
            .Character.ClaimId.ShouldBeNull();
    }

    // --- GroupsViewMode ---

    private CharacterGroup SetupChildGroup()
    {
        var rootId = _mock.Project.CharacterGroups.Single(x => x.IsRoot).CharacterGroupId;
        var group = _mock.CreateCharacterGroup(skipReinit: true);
        group.ParentCharacterGroupIds = [rootId];
        _mock.ReInitProjectInfo();
        return group;
    }

    [Fact]
    public void GroupsViewMode_Sections_InsertsGroupHeaderRows()
    {
        var childGroup = SetupChildGroup();

        var character = _mock.CreateCharacter("Вася");
        character.ParentCharacterGroupIds = [childGroup.CharacterGroupId];

        var result = BuildGrid(Config(groupsViewMode: RolesGridGroupsViewMode.Sections), [character]);

        // Ожидаем: заголовок root, заголовок childGroup, затем персонаж
        var rows = result.Rows;
        rows.Count.ShouldBe(3);
        rows[0].ShouldBeOfType<ProjectRoleGridGroupHeaderRowViewModel>();
        rows[1].ShouldBeOfType<ProjectRoleGridGroupHeaderRowViewModel>()
            .Group.Name.ShouldBe(childGroup.CharacterGroupName);
        rows[2].ShouldBeOfType<ProjectRoleGridCharacterRowViewModel>()
            .Character.Character.Name.ShouldBe("Вася");
    }

    [Fact]
    public void GroupsViewMode_Sections_RepeatsCharacterInMultipleGroups()
    {
        var rootId = _mock.Project.CharacterGroups.Single(x => x.IsRoot).CharacterGroupId;
        var groupA = SetupChildGroup();
        var groupB = SetupChildGroup();

        var character = _mock.CreateCharacter("Вася");
        character.ParentCharacterGroupIds = [groupA.CharacterGroupId, groupB.CharacterGroupId];

        var result = BuildGrid(Config(groupsViewMode: RolesGridGroupsViewMode.Sections), [character]);

        var charRows = result.Rows.OfType<ProjectRoleGridCharacterRowViewModel>().ToList();
        // Персонаж должен появиться дважды: один раз в groupA, один раз в groupB
        charRows.Count.ShouldBe(2);
        charRows[0].Character.Character.Name.ShouldBe("Вася");
        charRows[1].Character.Character.Name.ShouldBe("Вася");
    }

    [Fact]
    public void GroupsViewMode_None_NoRepetition()
    {
        var rootId = _mock.Project.CharacterGroups.Single(x => x.IsRoot).CharacterGroupId;
        var groupA = SetupChildGroup();
        var groupB = SetupChildGroup();

        var character = _mock.CreateCharacter("Вася");
        character.ParentCharacterGroupIds = [groupA.CharacterGroupId, groupB.CharacterGroupId];

        var result = BuildGrid(Config(groupsViewMode: RolesGridGroupsViewMode.None), [character]);

        var charRows = result.Rows.OfType<ProjectRoleGridCharacterRowViewModel>().ToList();
        // Без группировки — персонаж появляется только один раз
        charRows.ShouldHaveSingleItem().Character.Character.Name.ShouldBe("Вася");
        result.Rows.OfType<ProjectRoleGridGroupHeaderRowViewModel>().ShouldBeEmpty();
    }

    // --- GroupsViewMode.Tree ---

    private int RootGroupId => _mock.Project.CharacterGroups.Single(x => x.IsRoot).CharacterGroupId;

    private CharacterGroup CreateGroup(string name, int parentId)
    {
        var group = _mock.CreateCharacterGroup(skipReinit: true);
        group.CharacterGroupName = name;
        group.ParentCharacterGroupIds = [parentId];
        return group;
    }

    [Fact]
    public void Tree_DepthAndOrder_MatchesPreorderDfs()
    {
        // root -> (A, B), A -> (A1)
        var groupA = CreateGroup("A", RootGroupId);
        var groupB = CreateGroup("B", RootGroupId);
        var groupA1 = CreateGroup("A1", groupA.CharacterGroupId);
        _mock.ReInitProjectInfo();

        var character = _mock.CreateCharacter("Вася");
        character.ParentCharacterGroupIds = [groupA.CharacterGroupId];

        var result = BuildGrid(Config(groupsViewMode: RolesGridGroupsViewMode.Tree), [character]);

        var headers = result.Rows.OfType<ProjectRoleGridGroupHeaderRowViewModel>().ToList();
        headers.Select(h => h.Group.Name).ShouldBe(["test_1", "A", "A1", "B"]);
        headers.Select(h => h.Depth).ShouldBe([0, 1, 2, 1]);

        // Персонаж идёт сразу после заголовка своей группы (A), перед заголовком A1
        var rows = result.Rows.ToList();
        var groupAIndex = rows.IndexOf(headers[1]);
        var characterRow = rows.OfType<ProjectRoleGridCharacterRowViewModel>().ShouldHaveSingleItem();
        var characterIndex = rows.IndexOf(characterRow);
        var groupA1Index = rows.IndexOf(headers[2]);
        characterIndex.ShouldBe(groupAIndex + 1);
        groupA1Index.ShouldBe(characterIndex + 1);
    }

    [Fact]
    public void Tree_ParentGroupId_MatchesImmediateParentInTraversal()
    {
        // root -> A -> A1
        var groupA = CreateGroup("A", RootGroupId);
        var groupA1 = CreateGroup("A1", groupA.CharacterGroupId);
        _mock.ReInitProjectInfo();

        var result = BuildGrid(Config(groupsViewMode: RolesGridGroupsViewMode.Tree), []);

        var headers = result.Rows.OfType<ProjectRoleGridGroupHeaderRowViewModel>().ToList();
        var rootHeader = headers.Single(h => h.Depth == 0);
        var headerA = headers.Single(h => h.Group.Name == "A");
        var headerA1 = headers.Single(h => h.Group.Name == "A1");

        rootHeader.ParentGroupId.ShouldBeNull();
        headerA.ParentGroupId.ShouldBe(new CharacterGroupIdentification(_mock.ProjectInfo.ProjectId, RootGroupId));
        headerA1.ParentGroupId.ShouldBe(headerA.Group.CharacterGroupId);
    }

    [Fact]
    public void Tree_EmptyGroup_IsIncludedInOutput()
    {
        var emptyGroup = CreateGroup("Пустая группа", RootGroupId);
        _mock.ReInitProjectInfo();

        var result = BuildGrid(Config(groupsViewMode: RolesGridGroupsViewMode.Tree), []);

        result.Rows.OfType<ProjectRoleGridGroupHeaderRowViewModel>()
            .ShouldContain(h => h.Group.Name == emptyGroup.CharacterGroupName);
    }

    [Fact]
    public void Tree_GroupWithTwoParents_SecondOccurrenceIsNotFirstCopyAndNotExpanded()
    {
        // root -> (A, B); X — общий ребёнок A и B; у X есть персонаж и дочерняя группа Y
        var groupA = CreateGroup("A", RootGroupId);
        var groupB = CreateGroup("B", RootGroupId);
        var groupX = _mock.CreateCharacterGroup(skipReinit: true);
        groupX.CharacterGroupName = "X";
        groupX.ParentCharacterGroupIds = [groupA.CharacterGroupId, groupB.CharacterGroupId];
        var groupY = CreateGroup("Y", groupX.CharacterGroupId);
        _mock.ReInitProjectInfo();

        var character = _mock.CreateCharacter("Персонаж X");
        character.ParentCharacterGroupIds = [groupX.CharacterGroupId];

        var result = BuildGrid(Config(groupsViewMode: RolesGridGroupsViewMode.Tree), [character]);

        var xHeaders = result.Rows.OfType<ProjectRoleGridGroupHeaderRowViewModel>()
            .Where(h => h.Group.Name == "X").ToList();
        xHeaders.Count.ShouldBe(2);
        xHeaders[0].FirstCopy.ShouldBeTrue();
        xHeaders[1].FirstCopy.ShouldBeFalse();

        // Персонаж и дочерняя группа Y выведены только один раз (при первом вхождении X)
        result.Rows.OfType<ProjectRoleGridCharacterRowViewModel>().Count().ShouldBe(1);
        result.Rows.OfType<ProjectRoleGridGroupHeaderRowViewModel>().Count(h => h.Group.Name == "Y").ShouldBe(1);

        // Сразу после второго заголовка X ничего из его содержимого не идёт
        var secondXIndex = result.Rows.ToList().IndexOf(xHeaders[1]);
        secondXIndex.ShouldBe(result.Rows.Count - 1);
    }

    [Fact]
    public void Tree_CharacterInTwoGroups_SecondRowIsNotFirstCopy()
    {
        var groupA = CreateGroup("A", RootGroupId);
        var groupB = CreateGroup("B", RootGroupId);
        _mock.ReInitProjectInfo();

        // CreateField пишет прямо в ProjectInfo, а не в Project — вызывать после ReInitProjectInfo,
        // иначе следующий ReInitProjectInfo (или сам этот вызов) стёр бы поле.
        var field = _mock.CreateField("Описание", projectFieldVisibility: ProjectFieldVisibility.Public, showOnUnApprovedClaims: true);

        var character = _mock.CreateCharacter("Вася");
        character.ParentCharacterGroupIds = [groupA.CharacterGroupId, groupB.CharacterGroupId];

        var result = BuildGrid(Config(fields: [field.Id], groupsViewMode: RolesGridGroupsViewMode.Tree), [character]);

        var charRows = result.Rows.OfType<ProjectRoleGridCharacterRowViewModel>().ToList();
        charRows.Count.ShouldBe(2);
        charRows[0].FirstCopy.ShouldBeTrue();
        charRows[1].FirstCopy.ShouldBeFalse();

        // Повторная строка не возит fieldValues — клиент их не читает (рисует «см. выше»).
        charRows[0].FieldValues.ShouldNotBeEmpty();
        charRows[1].FieldValues.ShouldBeEmpty();
    }

    [Fact]
    public void Tree_PrivateBranch_NonMaster_BranchIsCutEntirely()
    {
        var privateGroup = CreateGroup("Приватная", RootGroupId); // IsPublic по умолчанию false
        var publicChild = CreateGroup("Публичный ребёнок", privateGroup.CharacterGroupId);
        publicChild.IsPublic = true;
        _mock.ReInitProjectInfo();

        var result = BuildGrid(Config(groupsViewMode: RolesGridGroupsViewMode.Tree), [], canViewPrivate: false);

        result.Rows.OfType<ProjectRoleGridGroupHeaderRowViewModel>()
            .ShouldNotContain(h => h.Group.Name == privateGroup.CharacterGroupName);
        result.Rows.OfType<ProjectRoleGridGroupHeaderRowViewModel>()
            .ShouldNotContain(h => h.Group.Name == publicChild.CharacterGroupName);
    }

    [Fact]
    public void Tree_PrivateBranch_Master_BranchIsShown()
    {
        var privateGroup = CreateGroup("Приватная", RootGroupId);
        var publicChild = CreateGroup("Публичный ребёнок", privateGroup.CharacterGroupId);
        publicChild.IsPublic = true;
        _mock.ReInitProjectInfo();

        var result = BuildGrid(Config(groupsViewMode: RolesGridGroupsViewMode.Tree), [], canViewPrivate: true);

        result.Rows.OfType<ProjectRoleGridGroupHeaderRowViewModel>()
            .ShouldContain(h => h.Group.Name == privateGroup.CharacterGroupName);
        result.Rows.OfType<ProjectRoleGridGroupHeaderRowViewModel>()
            .ShouldContain(h => h.Group.Name == publicChild.CharacterGroupName);
    }

    [Fact]
    public void Tree_SpecialGroup_SortedLastAmongSiblingsWithBoundExpression()
    {
        // Создаём спецгруппу первой, обычную — второй: по «естественному» порядку спецгруппа
        // была бы первой, но сортировка должна поставить её последней среди детей.
        var specialGroup = _mock.CreateCharacterGroup(skipReinit: true);
        specialGroup.CharacterGroupName = "Эльф";
        specialGroup.IsSpecial = true;
        specialGroup.ParentCharacterGroupIds = [RootGroupId];

        var regularGroup = CreateGroup("Обычная", RootGroupId);
        _mock.ReInitProjectInfo();

        _mock.AddField(f =>
        {
            f.FieldName = "Раса";
            f.FieldType = ProjectFieldType.Dropdown;
            f.CanPlayerView = true;
            f.Description = new MarkdownDbValue();
            f.MasterDescription = new MarkdownDbValue();
            f.DropdownValues.Add(new ProjectFieldDropdownValue
            {
                ProjectFieldDropdownValueId = 1,
                ProjectId = _mock.Project.ProjectId,
                Label = "Эльф",
                IsActive = true,
                CharacterGroupId = specialGroup.CharacterGroupId,
                Description = new MarkdownDbValue(),
                MasterDescription = new MarkdownDbValue(),
            });
        });

        // excludeSpecialGroups: false — как при явно заданном корне (просмотр конкретной подгруппы):
        // спецгруппа остаётся, но последней среди сиблингов.
        var result = BuildGrid(Config(groupsViewMode: RolesGridGroupsViewMode.Tree), [], excludeSpecialGroups: false);

        var headers = result.Rows.OfType<ProjectRoleGridGroupHeaderRowViewModel>().ToList();
        // root, затем дети: обычная группа перед спецгруппой (спецгруппы — последними)
        headers.Select(h => h.Group.Name).ShouldBe(["test_1", "Обычная", "Эльф"]);

        var specialHeader = headers.Single(h => h.Group.Name == "Эльф");
        specialHeader.BoundExpression.ShouldBe("Раса = Эльф");
    }

    [Fact]
    public void Tree_NullRoot_SpecialGroupsExcludedEntirely()
    {
        var specialGroup = _mock.CreateCharacterGroup(skipReinit: true);
        specialGroup.CharacterGroupName = "Эльф";
        specialGroup.IsSpecial = true;
        specialGroup.ParentCharacterGroupIds = [RootGroupId];

        var regularGroup = CreateGroup("Обычная", RootGroupId);
        _mock.ReInitProjectInfo();

        // excludeSpecialGroups: true — как при построении сетки от null-корня (без явно
        // заданной группы): спецгруппа не должна попасть в вывод вовсе.
        var result = BuildGrid(Config(groupsViewMode: RolesGridGroupsViewMode.Tree), [], excludeSpecialGroups: true);

        var headers = result.Rows.OfType<ProjectRoleGridGroupHeaderRowViewModel>().ToList();
        headers.Select(h => h.Group.Name).ShouldBe(["test_1", "Обычная"]);
    }

    [Fact]
    public void Tree_SecondLevelGroup_PathDoesNotIncludeRoot()
    {
        var groupA = CreateGroup("A", RootGroupId);
        var groupA1 = CreateGroup("A1", groupA.CharacterGroupId);
        _mock.ReInitProjectInfo();

        var result = BuildGrid(Config(groupsViewMode: RolesGridGroupsViewMode.Tree), []);

        var headerA1 = result.Rows.OfType<ProjectRoleGridGroupHeaderRowViewModel>()
            .Single(h => h.Group.Name == "A1");
        headerA1.Path.ShouldBe("A→A1");
    }

    [Fact]
    public void Tree_ActiveClaimsCount_CountsOnlyActiveClaims()
    {
        var character = _mock.CreateCharacter("Вася");
        _mock.CreateApprovedClaim(character, _mock.Player);
        var declinedClaim = _mock.CreateClaim(character, _mock.Master);
        declinedClaim.ClaimStatus = ClaimStatus.DeclinedByMaster;

        var result = BuildGrid(Config(groupsViewMode: RolesGridGroupsViewMode.Tree), [character]);

        var characterRow = result.Rows.OfType<ProjectRoleGridCharacterRowViewModel>().ShouldHaveSingleItem();
        characterRow.ActiveClaimsCount.ShouldBe(1);
    }

    // --- Классическая (транзиентная) сетка ролей: GameGroups/Index ---

    [Fact]
    public void ClassicRolesGridDefaults_Build_ProducesTransientPublicTreeConfig()
    {
        var groupId = _mock.ProjectInfo.GroupTree.RootGroupId;
        var descriptionField = new ProjectFieldIdentification(_mock.ProjectInfo.ProjectId, 42);

        var config = ClassicRolesGridDefaults.Build(groupId, "Все роли", descriptionField);

        config.ProjectRolesListId.ShouldBeNull(); // транзиентная сетка не имеет id
        config.Name.ShouldBe("Все роли");
        config.CharacterGroupId.ShouldBe(groupId);
        config.PublicMode.ShouldBeTrue();
        config.GroupsViewMode.ShouldBe(RolesGridGroupsViewMode.Tree);
        config.ShowRolesFilter.ShouldBe(ShowRolesFilter.All);
        config.ContactsColumn.ShouldBe(PlayerColumnMode.NameOnly);
        config.GroupsColumn.ShouldBe(ProjectRolesListVisibilityMode.None);
        config.Fields.ShouldHaveSingleItem().ShouldBe(descriptionField);
    }

    [Fact]
    public void ClassicRolesGridDefaults_Build_WithoutDescriptionField_HasNoColumns()
    {
        var config = ClassicRolesGridDefaults.Build(
            _mock.ProjectInfo.GroupTree.RootGroupId, "Все роли", descriptionField: null);

        config.Fields.ShouldBeEmpty();
    }

    [Fact]
    public void ClassicRolesGridDefaults_Build_NullGroupId_ProducesNullCharacterGroupId()
    {
        // Группа не указана в URL — сетка должна строиться от корня проекта, не используя
        // спецгруппы (как и сохранённая ProjectRolesList с CharacterGroupId == null).
        var config = ClassicRolesGridDefaults.Build(groupId: null, "Все роли", descriptionField: null);

        config.CharacterGroupId.ShouldBeNull();
    }

    [Fact]
    public void Build_TransientConfigWithoutId_RolesListIdIsNull()
    {
        var character = _mock.CreateCharacter("Вася");
        var config = new ProjectRolesList(
            ProjectRolesListId: null,
            "Все роли",
            CharacterGroupId: _mock.ProjectInfo.GroupTree.RootGroupId,
            PublicMode: true,
            Fields: [],
            ContactsColumn: PlayerColumnMode.NameOnly,
            GroupsColumn: ProjectRolesListVisibilityMode.None,
            GroupsViewMode: RolesGridGroupsViewMode.Tree,
            ShowRolesFilter: ShowRolesFilter.All);

        var result = BuildGrid(config, [character]);

        result.RolesListId.ShouldBeNull();
    }
}

