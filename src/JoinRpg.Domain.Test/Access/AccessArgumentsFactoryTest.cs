using JoinRpg.Common.PrimitiveTypes.Users;
using JoinRpg.DataModel.Mocks;
using JoinRpg.Domain.Access;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.DomainTypes.Characters.Claims.Accommodation;
using JoinRpg.DomainTypes.Characters.Claims.Finances;

namespace JoinRpg.Domain.Test.Access;

public class AccessArgumentsFactoryTest
{
    private MockedProject Mock { get; } = new MockedProject();

    private static UserIdentification MasterUser => new UserIdentification(2);
    private static UserIdentification PlayerUser => new UserIdentification(1);

    [Fact]
    public void HiddenCharacter_AnonymousUser_CannotView()
    {
        // Персонаж не публичный, пользователь не авторизован
        Mock.Character.IsPublic = false;
        var args = AccessArgumentsFactory.Create(Mock.Character, (UserIdentification?)null, Mock.ProjectInfo);
        args.CanViewCharacterAtAll.ShouldBeFalse();
    }

    [Fact]
    public void HiddenCharacter_MasterUser_CanView()
    {
        // Персонаж не публичный, но пользователь — мастер проекта
        Mock.Character.IsPublic = false;
        var args = AccessArgumentsFactory.Create(Mock.Character, MasterUser, Mock.ProjectInfo);
        args.CanViewCharacterAtAll.ShouldBeTrue();
    }

    [Fact]
    public void HiddenCharacter_ApprovedPlayer_CanView()
    {
        // Персонаж не публичный, но пользователь — утверждённый игрок
        Mock.Character.IsPublic = false;
        _ = Mock.CreateApprovedClaim(Mock.Character, Mock.Player);
        var args = AccessArgumentsFactory.Create(Mock.Character, PlayerUser, Mock.ProjectInfo);
        args.CanViewCharacterAtAll.ShouldBeTrue();
    }

    [Fact]
    public void PublicCharacter_AnonymousUser_CanView()
    {
        // Персонаж публичный — виден всем
        Mock.Character.IsPublic = true;
        var args = AccessArgumentsFactory.Create(Mock.Character, (UserIdentification?)null, Mock.ProjectInfo);
        args.CanViewCharacterAtAll.ShouldBeTrue();
    }

    [Fact]
    public void HiddenCharacter_PublishedProject_AnonCanView()
    {
        // Опубликованные вводные открывают все персонажи для чтения
        Mock.Character.IsPublic = false;
        Mock.Project.Details.PublishPlot = true;
        Mock.ReInitProjectInfo();
        var args = AccessArgumentsFactory.Create(Mock.Character, (UserIdentification?)null, Mock.ProjectInfo);
        args.CanViewCharacterAtAll.ShouldBeTrue();
    }

    [Fact]
    public void HiddenCharacter_OtherPlayer_CannotView()
    {
        // Чужой игрок не должен видеть скрытого персонажа другого игрока
        Mock.Character.IsPublic = false;
        _ = Mock.CreateApprovedClaim(Mock.Character, Mock.Player);
        var otherPlayer = new UserIdentification(99);
        var args = AccessArgumentsFactory.Create(Mock.Character, otherPlayer, Mock.ProjectInfo);
        args.CanViewCharacterAtAll.ShouldBeFalse();
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public void NewCharacter_OnlyMasterHasAccess(int userId, bool expectedMasterAccess)
    {
        Mock.Project.Details.PublishPlot = true;
        Mock.ReInitProjectInfo();

        var character = new NewCharacterTarget(Mock.ProjectInfo, CharacterType.Player, [Mock.ProjectInfo.GroupTree.RootGroupId]);

        var args = AccessArgumentsFactory.CreateForNewCharacter(character, new UserIdentification(userId));

        args.ShouldBe(new AccessArguments(
            MasterAccess: expectedMasterAccess,
            PlayerAccessToCharacter: false,
            PlayerAccesToClaim: false,
            EditAllowed: true,
            GamePlotPublishedToAll: true,
            CharacterPublic: false,
            IsCapitan: false,
            CanManageClaim: false));
    }

    [Theory]
    [InlineData(CharacterVisibility.Public, true)]
    // Скрыт только игрок, сам персонаж виден всем
    [InlineData(CharacterVisibility.PlayerHidden, true)]
    [InlineData(CharacterVisibility.Private, false)]
    public void CharacterInfo_Stranger_CanViewUnlessPrivate(CharacterVisibility visibility, bool canView)
    {
        var character = MakeCharacterInfo(visibility);

        AccessArguments[] strangerAccess =
        [
            AccessArgumentsFactory.Create(character, (UserIdentification?)null),
            AccessArgumentsFactory.Create(character, PlayerUser),
            AccessArgumentsFactory.Create(character, claim: null, PlayerUser),
            AccessArgumentsFactory.CreateForAdd(character, PlayerUser),
        ];

        foreach (var args in strangerAccess)
        {
            args.CanViewCharacterAtAll.ShouldBe(canView);
            args.CanViewCharacterName.ShouldBe(canView);
        }
    }

    #region Права при сохранении полей: (CharacterInfo, CharacterClaimInfo?)

    [Fact]
    public void SavingFields_ApprovedClaimNotYetInAggregate_PlayerKeepsCharacterAccess()
    {
        // Главный случай ради которого перегрузка и заведена: при принятии заявки мастером
        // статус и ApprovedClaimId проставлены в памяти, но агрегат грузится из БД и о них
        // не знает. Без учёта сохраняемой заявки игрок потерял бы доступ к своему персонажу.
        var character = MakeCharacterInfo();
        var approvedClaim = MakeClaimInfo(ClaimStatus.Approved, PlayerUser);

        var args = AccessArgumentsFactory.Create(character, approvedClaim, PlayerUser);

        args.PlayerAccessToCharacter.ShouldBeTrue();
        args.PlayerAccesToClaim.ShouldBeTrue();
    }

    [Fact]
    public void SavingFields_UnapprovedClaim_GivesClaimAccessButNotCharacterAccess()
    {
        var character = MakeCharacterInfo();
        var claim = MakeClaimInfo(ClaimStatus.AddedByUser, PlayerUser);

        var args = AccessArgumentsFactory.Create(character, claim, PlayerUser);

        args.PlayerAccesToClaim.ShouldBeTrue();
        args.PlayerAccessToCharacter.ShouldBeFalse();
    }

    [Fact]
    public void SavingFields_ForeignApprovedClaim_GivesNoAccess()
    {
        var character = MakeCharacterInfo();
        var claim = MakeClaimInfo(ClaimStatus.Approved, new UserIdentification(99));

        var args = AccessArgumentsFactory.Create(character, claim, PlayerUser);

        args.PlayerAccessToCharacter.ShouldBeFalse();
        args.PlayerAccesToClaim.ShouldBeFalse();
    }

    [Fact]
    public void SavingFields_WithoutClaim_MatchesCharacterOnlyRule()
    {
        // Без заявки правило то же, что у перегрузки по одному персонажу.
        var character = MakeCharacterInfo();

        var args = AccessArgumentsFactory.Create(character, claim: null, PlayerUser);

        args.ShouldBe(AccessArgumentsFactory.Create(character, PlayerUser));
    }

    [Fact]
    public void SavingFields_Master_HasMasterAccess()
    {
        var character = MakeCharacterInfo();

        var args = AccessArgumentsFactory.Create(character, claim: null, MasterUser);

        args.MasterAccess.ShouldBeTrue();
    }

    #region Управление заявкой: ответственный мастер или мастер с правом CanManageClaims

    [Fact]
    public void ManageClaim_ResponsibleMasterWithoutPermission_CanManage()
    {
        var master = CreateMasterWithoutManageClaims();
        CanManage(responsible: master, user: master).ShouldBeTrue();
    }

    [Fact]
    public void ManageClaim_NotResponsibleMasterWithPermission_CanManage()
        => CanManage(responsible: new UserIdentification(500), user: MasterUser).ShouldBeTrue();

    [Fact]
    public void ManageClaim_NotResponsibleMasterWithoutPermission_CannotManage()
    {
        var master = CreateMasterWithoutManageClaims();
        CanManage(responsible: MasterUser, user: master).ShouldBeFalse();
    }

    [Fact]
    public void ManageClaim_PlayerOfClaim_CannotManage()
        => CanManage(responsible: MasterUser, user: PlayerUser).ShouldBeFalse();

    [Fact]
    public void ManageClaim_Anonymous_CannotManage()
        => CanManage(responsible: MasterUser, user: null).ShouldBeFalse();

    [Fact]
    public void ManageClaim_ResponsibleWhoIsNoLongerMaster_CanManage()
    {
        var exMaster = new UserIdentification(500);
        CanManage(responsible: exMaster, user: exMaster).ShouldBeTrue();
    }

    [Fact]
    public void ManageClaim_FromEntity_SameRule()
    {
        var claim = Mock.CreateClaim(Mock.Character, Mock.Player);

        AccessArgumentsFactory.Create(claim, MasterUser.Value, Mock.ProjectInfo).CanManageClaim.ShouldBeTrue();
        AccessArgumentsFactory.Create(claim, PlayerUser.Value, Mock.ProjectInfo).CanManageClaim.ShouldBeFalse();
    }

    [Fact]
    public void ManageClaim_WithoutClaim_CannotManage()
        => AccessArgumentsFactory.Create(MakeCharacterInfo(), claim: null, MasterUser).CanManageClaim.ShouldBeFalse();

    [Fact]
    public void ManageClaim_WithoutMasterAccess_IsDropped()
    {
        var claim = MakeClaimInfo(ClaimStatus.Approved, PlayerUser);

        var args = AccessArgumentsFactory.Create(MakeCharacterInfo(), claim, MasterUser).WithoutMasterAccess();

        args.CanManageClaim.ShouldBeFalse();
    }

    private bool CanManage(UserIdentification responsible, UserIdentification? user)
    {
        var claim = MakeClaimInfo(ClaimStatus.AddedByUser, PlayerUser) with { ResponsibleMasterId = responsible };
        return AccessArgumentsFactory.Create(MakeCharacterInfo(), claim, user).CanManageClaim;
    }

    private UserIdentification CreateMasterWithoutManageClaims()
    {
        var master = Mock.CreateMaster();
        Mock.Project.ProjectAcls.Single(acl => acl.UserId == master.UserId).CanManageClaims = false;
        Mock.ReInitProjectInfo();
        return new UserIdentification(master.UserId);
    }

    #endregion

    private CharacterInfo MakeCharacterInfo(CharacterVisibility visibility = CharacterVisibility.Public)
        => CharacterInfo.ForNewCharacter(
            new CharacterIdentification(Mock.ProjectInfo.ProjectId, Mock.Character.CharacterId),
            Mock.ProjectInfo,
            Mock.Character.CharacterName,
            new CharacterTypeInfo(CharacterType.Player, IsHot: false, SlotLimit: null, SlotName: null, visibility),
            hidePlayerForCharacter: visibility == CharacterVisibility.PlayerHidden,
            [Mock.ProjectInfo.GroupTree.RootGroupId],
            FieldLayerContainer.Empty(Mock.ProjectInfo),
            new UserIdentification(Mock.Master.UserId),
            DateTime.UtcNow);

    private CharacterClaimInfo MakeClaimInfo(ClaimStatus status, UserIdentification playerId)
        => new(
            // Положительный, но заведомо не из мока: отрицательное значение ссылка на группу
            // проживающих прочла бы как группу, а не как заявку-одиночку (ADR022).
            new ClaimIdentification(Mock.ProjectInfo.ProjectId, 999_999),
            new UserInfoHeader(playerId, new UserDisplayName("Игрок", null), Avatar: null),
            status,
            DenialStatus: null,
            ResponsibleMasterId: new UserIdentification(Mock.Master.UserId),
            CreateDate: DateTime.UtcNow,
            LastUpdateDateTime: DateTime.UtcNow,
            MasterAcceptedDate: null,
            MasterDeclinedDate: null,
            PlayerDeclinedDate: null,
            CheckInDate: null,
            LastPlayerCommentAt: null,
            LastMasterCommentAt: null,
            LastMasterCommentBy: null,
            LastVisibleMasterCommentAt: null,
            LastVisibleMasterCommentBy: null,
            CommentDiscussionId: new CommentDiscussionId(1),
            Finance: new ClaimFinanceInfo(
                FixedFee: null,
                PreferentialFeeUser: false,
                FeePaid: 0,
                AccommodationFee: 0,
                OperationsRequireModeration: false),
            AccommodationTypeId: null,
            AccommodationGroupId: AccommodationGroupIdentification.From(
                new ClaimIdentification(Mock.ProjectInfo.ProjectId, 999_999)),
            PlayerAllowedSensitiveData: false,
            Fields: FieldLayerContainer.Empty(Mock.ProjectInfo));

    #endregion
}
