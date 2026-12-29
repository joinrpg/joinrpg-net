using JoinRpg.DataModel;
using JoinRpg.DataModel.Mocks;
using JoinRpg.Domain;
using JoinRpg.Domain.Problems;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.DomainTypes.Characters.Claims.Accommodation;
using JoinRpg.DomainTypes.Characters.Claims.Finances;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Services.Impl.Accommodation;
using JoinRpg.Services.Impl.Claims;
using JoinRpg.Services.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;

namespace JoinRpg.Services.Impl.Test.Claims;

/// <summary>
/// Юнит-тесты методов <see cref="ClaimServiceImpl"/>, переведённых на
/// <c>ICharacterPropsService</c> (ADR014). До миграции тестов у сервиса не было вовсе.
/// </summary>
public class ClaimServiceImplTest : ClaimServiceTestBase
{
    private ClaimServiceImpl CreateService(int? currentUserId = null, IClaimProblemValidator? validator = null)
    {
        var currentUser = CreateCurrentUser(currentUserId);
        return new ClaimServiceImpl(
            unitOfWork,
            currentUser,
            metadataRepository,
            validator ?? new FakeProblemValidator(),
            NullLogger<CharacterServiceImpl>.Instance,
            CreatePropsService(currentUserId),
            impersonateAccessor,
            CreateUserFieldValidator(),
            CreateFieldSetupService(currentUserId),
            new FakeClaimInfoRepository(mock));
    }

    private Claim CreateClaim(ClaimStatus status, string characterName = "Вася", bool toSlot = false)
    {
        var character = toSlot ? mock.CreateSlot(characterName) : mock.CreateCharacter(characterName);
        var claim = mock.CreateClaim(character, mock.Player);
        claim.ClaimStatus = status;
        mock.ReInitProjectInfo();
        return claim;
    }

    /// <summary>
    /// Валидатор с фиксированным набором проблем: сервисной логике важен сам список, а когда какая
    /// проблема появляется — знают тесты правил в <c>JoinRpg.Domain.Test</c>.
    /// </summary>
    private static FixedProblemsValidator FixedValidator(IReadOnlyCollection<ClaimProblem> problems)
        => new(problems);

    private sealed class FixedProblemsValidator(IReadOnlyCollection<ClaimProblem> problems) : IClaimProblemValidator
    {
        public IEnumerable<ClaimProblem> Validate(
            ClaimInfo context, ProblemSeverity minimalSeverity = ProblemSeverity.Hint)
            => problems;

        public IEnumerable<FieldRelatedProblem> ValidateFieldsOnly(ClaimInfo context) => [];

        public IEnumerable<FieldRelatedProblem> ValidateFieldsOnly(ClaimInfo context, IEnumerable<ProjectFieldIdentification> fields)
            => [];
    }

    #region OnHoldByMaster

    [Fact]
    public async Task OnHoldByMaster_ChangesStatus_SavesOnce_AndNotifiesOnce()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);

        await CreateService().OnHoldByMaster(claim.GetId(), "подождём");

        claim.ClaimStatus.ShouldBe(ClaimStatus.OnHold);
        SaveChangesCallCount.ShouldBe(1);
        SentNotifications.Count.ShouldBe(1);
    }

    [Fact]
    public async Task OnHoldByMaster_ByPlayer_Throws_AndDoesNotSave()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);

        _ = await Should.ThrowAsync<NoAccessToProjectException>(
            () => CreateService(mock.Player.UserId).OnHoldByMaster(claim.GetId(), "подождём"));

        claim.ClaimStatus.ShouldBe(ClaimStatus.AddedByUser);
        SaveChangesCallCount.ShouldBe(0);
        SentNotifications.ShouldBeEmpty();
    }

    #endregion

    #region DeclineByPlayer

    [Fact]
    public async Task DeclineByPlayer_ChangesStatus_SavesOnce_AndNotifiesOnce()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);

        await CreateService(mock.Player.UserId).DeclineByPlayer(claim.GetId(), "передумал");

        claim.ClaimStatus.ShouldBe(ClaimStatus.DeclinedByUser);
        claim.PlayerDeclinedDate.ShouldNotBeNull();
        claim.PlayerAllowedSenstiveData.ShouldBeFalse();
        SaveChangesCallCount.ShouldBe(1);
        SentNotifications.Count.ShouldBe(1);
    }

    [Fact]
    public async Task DeclineByPlayer_ByMaster_Throws_AndDoesNotSave()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);

        _ = await Should.ThrowAsync<PlayerOnlyException>(
            () => CreateService().DeclineByPlayer(claim.GetId(), "передумал"));

        claim.ClaimStatus.ShouldBe(ClaimStatus.AddedByUser);
        SaveChangesCallCount.ShouldBe(0);
        SentNotifications.ShouldBeEmpty();
    }

    #endregion

    #region DeclineByMaster

    /// <summary>
    /// Заводит заявкам общее поселение в комнате — тогда отказ порождает уведомление о выезде.
    /// </summary>
    private AccommodationRequest CreateAccommodation(params Claim[] claims)
    {
        var request = mock.CreateAccommodationRequest(mock.CreateAccommodationType(), claims);
        _ = mock.CreateRoom(request);
        return request;
    }

    /// <summary>Состав группы — по внешнему ключу заявок (ADR022 §4).</summary>
    private IReadOnlyCollection<Claim> MembersOf(AccommodationRequest group)
        => [.. mock.Project.Claims.Where(claim => claim.AccommodationRequest_Id == group.Id)];

    [Fact]
    public async Task DeclineByMaster_ChangesStatus_SavesOnce_AndNotifiesOnce()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        claim.PlayerAllowedSenstiveData = true;

        await CreateService().DeclineByMaster(
            claim.GetId(), ClaimDenialReason.NotSuitable, "не подходит", deleteCharacter: false);

        claim.ClaimStatus.ShouldBe(ClaimStatus.DeclinedByMaster);
        claim.MasterDeclinedDate.ShouldNotBeNull();
        claim.ClaimDenialStatus.ShouldBe(ClaimDenialReason.NotSuitable);
        claim.PlayerAllowedSenstiveData.ShouldBeFalse();
        SaveChangesCallCount.ShouldBe(1);
        SentNotifications.Count.ShouldBe(1);
    }

    [Fact]
    public async Task DeclineByMaster_OfApprovedClaim_ClearsApprovedClaim()
    {
        var character = mock.CreateCharacter("Вася");
        var claim = mock.CreateApprovedClaim(character, mock.Player);
        mock.ReInitProjectInfo();

        await CreateService().DeclineByMaster(
            claim.GetId(), ClaimDenialReason.Refused, "отказ", deleteCharacter: false);

        claim.ClaimStatus.ShouldBe(ClaimStatus.DeclinedByMaster);
        character.ApprovedClaimId.ShouldBeNull();
        character.IsActive.ShouldBeTrue();
        SaveChangesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task DeclineByMaster_ByPlayer_Throws_AndDoesNotSave()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);

        _ = await Should.ThrowAsync<NoAccessToProjectException>(
            () => CreateService(mock.Player.UserId).DeclineByMaster(
                claim.GetId(), ClaimDenialReason.Refused, "отказ", deleteCharacter: false));

        claim.ClaimStatus.ShouldBe(ClaimStatus.AddedByUser);
        SaveChangesCallCount.ShouldBe(0);
        SentNotifications.ShouldBeEmpty();
    }

    /// <summary>
    /// Удалять персонажа можно только вместе с отказом по утверждённой заявке — иначе персонажа
    /// «под заявкой» просто нет.
    /// </summary>
    [Fact]
    public async Task DeclineByMaster_DeletingCharacterOfNotApprovedClaim_Throws_AndDoesNotSave()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        claim.Character.DirectlyRelatedPlotElements = [];

        _ = await Should.ThrowAsync<InvalidOperationException>(
            () => CreateService().DeclineByMaster(
                claim.GetId(), ClaimDenialReason.Removed, "удаляем", deleteCharacter: true));

        claim.Character.IsActive.ShouldBeTrue();
        SaveChangesCallCount.ShouldBe(0);
        SentNotifications.ShouldBeEmpty();
    }

    /// <summary>
    /// Удаление персонажа при отклонении заявки — мягкое, и связи с сюжетами оно рвать не должно:
    /// <c>RestoreByMaster</c> умеет вернуть заявку, а оборванные связи не вернулись бы.
    /// </summary>
    [Fact]
    public async Task DeclineByMaster_DeletingCharacter_KeepsPlotLinks()
    {
        var character = mock.CreateCharacter("Вася");
        var plot = new PlotElement
        {
            PlotElementId = 1,
            ProjectId = mock.Project.ProjectId,
            Project = mock.Project,
            TargetCharacters = [character],
        };
        character.DirectlyRelatedPlotElements = [plot];
        var claim = mock.CreateApprovedClaim(character, mock.Player);
        mock.ReInitProjectInfo();

        await CreateService().DeclineByMaster(
            claim.GetId(), ClaimDenialReason.Removed, "удаляем", deleteCharacter: true);

        character.IsActive.ShouldBeFalse();
        character.DirectlyRelatedPlotElements.ShouldContain(plot);
    }

    [Fact]
    public async Task DeclineByMaster_DeletingCharacterOfApprovedClaim_DeactivatesCharacter()
    {
        var character = mock.CreateCharacter("Вася");
        character.DirectlyRelatedPlotElements = [];
        var claim = mock.CreateApprovedClaim(character, mock.Player);
        mock.ReInitProjectInfo();

        await CreateService().DeclineByMaster(
            claim.GetId(), ClaimDenialReason.Removed, "удаляем", deleteCharacter: true);

        character.IsActive.ShouldBeFalse();
        character.ApprovedClaimId.ShouldBeNull();
        SaveChangesCallCount.ShouldBe(1);
        SentNotifications.Count.ShouldBe(1);
    }

    /// <summary>
    /// Уведомление о выезде из комнаты уходит строго ПОСЛЕ уведомления по комментарию — так было до
    /// миграции, и порядок остаётся частью контракта (ADR014, §3).
    /// </summary>
    [Fact]
    public async Task DeclineByMaster_WithAccommodation_SendsLeaveRoomNotificationAfterComment()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        var accommodationRequest = CreateAccommodation(claim);

        await CreateService().DeclineByMaster(
            claim.GetId(), ClaimDenialReason.Refused, "отказ", deleteCharacter: false);

        // Заявка вышла из группы ключом, а опустевшая группа удалена.
        claim.AccommodationRequest_Id.ShouldBeNull();
        mock.AccommodationRequests.ShouldNotContain(accommodationRequest);

        var notification = SentRoomNotifications.ShouldHaveSingleItem();
        notification.Kind.ShouldBe(RoomOccupancyChangeKind.ClaimDeclined);
        notification.Initiator.UserId.ShouldBe(mock.Master.GetId());
        notification.Changed.ShouldBe([claim.GetId()]);
        // Выезжающий не должен попасть ещё и в соседей: Remaining считается по составу комнаты
        // ДО изъятия заявки из группы.
        notification.Remaining.ShouldBeEmpty();

        SentInOrder.Count.ShouldBe(2);
        _ = SentInOrder[0].ShouldBeOfType<ClaimSimpleChangedNotification>();
        _ = SentInOrder[1].ShouldBeOfType<RoomOccupancyNotification>();
    }

    /// <summary>
    /// Сосед по комнате обязан попасть в <c>Remaining</c>, а выезжающий — нет. Считается это
    /// строго до изъятия заявки из группы поселения, поэтому вычитание выезжающего явное.
    /// </summary>
    [Fact]
    public async Task DeclineByMaster_WithNeighbour_PutsNeighbourIntoRemaining()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        var neighbourClaim = CreateClaim(ClaimStatus.AddedByUser, "Сосед");
        var request = CreateAccommodation(claim, neighbourClaim);

        await CreateService().DeclineByMaster(
            claim.GetId(), ClaimDenialReason.Refused, "отказ", deleteCharacter: false);

        // Группа не опустела — сосед в ней остался, значит удалять её нечего.
        claim.AccommodationRequest_Id.ShouldBeNull();
        neighbourClaim.AccommodationRequest_Id.ShouldBe(request.Id);
        mock.AccommodationRequests.ShouldContain(request);
        MembersOf(request).ShouldBe([neighbourClaim]);

        var notification = SentRoomNotifications.ShouldHaveSingleItem();
        notification.Changed.ShouldBe([claim.GetId()]);
        notification.Remaining.ShouldBe([neighbourClaim.GetId()]);
    }

    /// <summary>
    /// Комната, её название и категория в уведомлении о выезде — из плана поселения (ADR022 §4), а
    /// соседи — все жильцы комнаты, включая соседние группы, без выезжающего.
    /// </summary>
    [Fact]
    public async Task DeclineByMaster_FromSharedRoom_NotificationDescribesRoomFromPlan()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        var groupmate = CreateClaim(ClaimStatus.AddedByUser, "Сосед по группе");
        var roommate = CreateClaim(ClaimStatus.AddedByUser, "Сосед по комнате");
        var type = mock.CreateAccommodationType("Домик");
        var group = mock.CreateAccommodationRequest(type, claim, groupmate);
        var room = mock.CreateRoom(group, "Домик №7");
        var otherGroup = mock.CreateAccommodationRequest(type, roommate);
        otherGroup.AccommodationId = room.Id;

        await CreateService().DeclineByMaster(
            claim.GetId(), ClaimDenialReason.Refused, "отказ", deleteCharacter: false);

        var notification = SentRoomNotifications.ShouldHaveSingleItem();
        notification.RoomId.ShouldBe(new AccommodationRoomIdentification(ProjectId, room.Id));
        notification.RoomName.ShouldBe("Домик №7");
        notification.RoomCategoryId.ShouldBe(new RoomCategoryIdentification(ProjectId, room.RoomCategoryId));
        notification.Changed.ShouldBe([claim.GetId()]);
        notification.Remaining.ShouldBe([groupmate.GetId(), roommate.GetId()], ignoreOrder: true);

        // Группа не опустела — остаётся.
        mock.AccommodationRequests.ShouldContain(group);
        MembersOf(group).ShouldBe([groupmate]);
    }

    /// <summary>
    /// Нерасселённая группа: уведомления о выезде нет, а опустевшая группа всё равно удаляется.
    /// </summary>
    [Fact]
    public async Task DeclineByPlayer_SoleMemberOfUnplacedGroup_RemovesGroup_WithoutRoomNotification()
    {
        var character = mock.CreateCharacter("Вася");
        var claim = mock.CreateApprovedClaim(character, mock.Player);
        var group = mock.CreateAccommodationRequest(mock.CreateAccommodationType(), claim);
        mock.ReInitProjectInfo();

        await CreateService(mock.Player.UserId).DeclineByPlayer(claim.GetId(), "передумал");

        claim.AccommodationRequest_Id.ShouldBeNull();
        mock.AccommodationRequests.ShouldNotContain(group);
        SentRoomNotifications.ShouldBeEmpty();
        SaveChangesCallCount.ShouldBe(1);
    }

    #endregion

    #region RestoreByMaster

    [Fact]
    public async Task RestoreByMaster_MovesClaimToAnotherCharacter_SavesOnce_AndNotifiesOnce()
    {
        var claim = CreateClaim(ClaimStatus.DeclinedByMaster);
        claim.ClaimDenialStatus = ClaimDenialReason.Removed;
        var target = mock.CreateCharacter("Петя");
        target.IsActive = false;
        mock.ReInitProjectInfo();

        await CreateService().RestoreByMaster(claim.GetId(), "вернём", target.GetId());

        claim.ClaimStatus.ShouldBe(ClaimStatus.AddedByMaster);
        claim.ClaimDenialStatus.ShouldBeNull();
        claim.Character.ShouldBe(target);
        target.IsActive.ShouldBeTrue();
        SaveChangesCallCount.ShouldBe(1);
        SentNotifications.Count.ShouldBe(1);
    }

    /// <summary>
    /// Персонаж, куда восстанавливают заявку, уже занят другой утверждённой заявкой.
    /// </summary>
    [Fact]
    public async Task RestoreByMaster_ToOccupiedCharacter_Throws_AndDoesNotSave()
    {
        var claim = CreateClaim(ClaimStatus.DeclinedByMaster);
        var target = mock.CreateCharacter("Петя");
        _ = mock.CreateApprovedClaim(target, mock.Master);
        mock.ReInitProjectInfo();

        _ = await Should.ThrowAsync<ClaimTargetIsNotAcceptingClaims>(
            () => CreateService().RestoreByMaster(claim.GetId(), "вернём", target.GetId()));

        SaveChangesCallCount.ShouldBe(0);
        SentNotifications.ShouldBeEmpty();
    }

    /// <summary>
    /// При <c>StrictlyOneCharacter</c> заявку из листа ожидания нельзя вернуть в работу, если у
    /// игрока уже утверждена другая (#5395).
    /// </summary>
    [Fact]
    public async Task RestoreByMaster_OnHoldWhenPlayerHasApprovedClaim_Throws_AndDoesNotSave()
    {
        var claim = CreateClaim(ClaimStatus.OnHold);
        _ = mock.CreateApprovedClaim(mock.CreateCharacter("Петя"), mock.Player);
        mock.ReInitProjectInfo();
        mock.ProjectInfo.ClaimSettings.StrictlyOneCharacter.ShouldBeTrue();

        _ = await Should.ThrowAsync<OnlyOneApprovedClaimException>(
            () => CreateService().RestoreByMaster(claim.GetId(), "вернём", claim.Character.GetId()));

        claim.ClaimStatus.ShouldBe(ClaimStatus.OnHold);
        SaveChangesCallCount.ShouldBe(0);
        SentNotifications.ShouldBeEmpty();
    }

    /// <summary>
    /// Отклонённой заявки правило касается так же, как заявки «на паузе».
    /// </summary>
    [Fact]
    public async Task RestoreByMaster_DeclinedWhenPlayerHasApprovedClaim_Throws_AndDoesNotSave()
    {
        var claim = CreateClaim(ClaimStatus.DeclinedByMaster);
        _ = mock.CreateApprovedClaim(mock.CreateCharacter("Петя"), mock.Player);
        mock.ReInitProjectInfo();

        _ = await Should.ThrowAsync<OnlyOneApprovedClaimException>(
            () => CreateService().RestoreByMaster(claim.GetId(), "вернём", claim.Character.GetId()));

        claim.ClaimStatus.ShouldBe(ClaimStatus.DeclinedByMaster);
        SaveChangesCallCount.ShouldBe(0);
    }

    /// <summary>
    /// Неутверждённая заявка того же игрока восстановлению не мешает.
    /// </summary>
    [Fact]
    public async Task RestoreByMaster_WhenPlayerHasOnlyUnapprovedClaim_Restores()
    {
        var claim = CreateClaim(ClaimStatus.OnHold);
        _ = CreateClaim(ClaimStatus.AddedByUser, "Петя");

        await CreateService().RestoreByMaster(claim.GetId(), "вернём", claim.Character.GetId());

        claim.ClaimStatus.ShouldNotBe(ClaimStatus.OnHold);
        SaveChangesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task RestoreByMaster_ByPlayer_Throws_AndDoesNotSave()
    {
        var claim = CreateClaim(ClaimStatus.DeclinedByMaster);

        _ = await Should.ThrowAsync<NoAccessToProjectException>(
            () => CreateService(mock.Player.UserId)
                .RestoreByMaster(claim.GetId(), "вернём", claim.Character.GetId()));

        claim.ClaimStatus.ShouldBe(ClaimStatus.DeclinedByMaster);
        SaveChangesCallCount.ShouldBe(0);
        SentNotifications.ShouldBeEmpty();
    }

    #endregion

    #region ApproveByMaster

    [Fact]
    public async Task ApproveByMaster_ApprovesClaim_SavesOnce_AndNotifiesOnce()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        claim.Character.IsHot = true;

        await CreateService().ApproveByMaster(claim.GetId(), "принято");

        claim.ClaimStatus.ShouldBe(ClaimStatus.Approved);
        claim.MasterAcceptedDate.ShouldNotBeNull();
        claim.Character.ApprovedClaimId.ShouldBe(claim.ClaimId);
        claim.Character.ApprovedClaim.ShouldBe(claim);
        claim.Character.IsHot.ShouldBeFalse();
        SaveChangesCallCount.ShouldBe(1);
        SentNotifications.Count.ShouldBe(1);
    }

    [Fact]
    public async Task ApproveByMaster_OfCheckedInClaim_Throws_AndDoesNotSave()
    {
        var character = mock.CreateCharacter("Вася");
        var claim = mock.CreateCheckedInClaim(character, mock.Player);
        mock.ReInitProjectInfo();

        _ = await Should.ThrowAsync<ClaimWrongStatusException>(
            () => CreateService().ApproveByMaster(claim.GetId(), "принято"));

        claim.ClaimStatus.ShouldBe(ClaimStatus.CheckedIn);
        SaveChangesCallCount.ShouldBe(0);
        SentNotifications.ShouldBeEmpty();
    }

    /// <summary>
    /// Две заявки, поданные на свободного персонажа: принять вторую, когда первая уже принята,
    /// нельзя. Иначе на персонаже две принятые заявки, и его снимок больше не загружается (#5645).
    /// </summary>
    [Fact]
    public async Task ApproveByMaster_WhenCharacterHasOtherApprovedClaim_Throws_AndDoesNotSave()
    {
        var character = mock.CreateCharacter("Вася");
        var approved = mock.CreateApprovedClaim(character, mock.Master);
        var claim = mock.CreateClaim(character, mock.Player);
        claim.ClaimStatus = ClaimStatus.AddedByUser;
        mock.ReInitProjectInfo();

        _ = await Should.ThrowAsync<ClaimTargetIsNotAcceptingClaims>(
            () => CreateService().ApproveByMaster(claim.GetId(), "принято"));

        claim.ClaimStatus.ShouldBe(ClaimStatus.AddedByUser);
        character.ApprovedClaimId.ShouldBe(approved.ClaimId);
        SaveChangesCallCount.ShouldBe(0);
        SentNotifications.ShouldBeEmpty();
    }

    [Fact]
    public async Task ApproveByMaster_ByPlayer_Throws_AndDoesNotSave()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);

        _ = await Should.ThrowAsync<NoAccessToProjectException>(
            () => CreateService(mock.Player.UserId).ApproveByMaster(claim.GetId(), "принято"));

        claim.ClaimStatus.ShouldBe(ClaimStatus.AddedByUser);
        SaveChangesCallCount.ShouldBe(0);
        SentNotifications.ShouldBeEmpty();
    }

    /// <summary>
    /// Автоотклонение прочих заявок того же игрока читает навигацию <c>claim.Player.Claims</c>.
    /// Если её не загрузить (в бою — <c>Include(c =&gt; c.Player.Claims)</c>), список окажется пуст
    /// и автоотклонение тихо исчезнет — без единой ошибки. Поэтому тест обязателен.
    /// </summary>
    [Fact]
    public async Task ApproveByMaster_WithStrictlyOneCharacter_DeclinesOtherPendingClaimsOfSamePlayer()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        var otherClaim = CreateClaim(ClaimStatus.AddedByUser, "Петя");

        // По умолчанию у мока EnableManyCharacters == false, то есть StrictlyOneCharacter == true.
        mock.ProjectInfo.ClaimSettings.StrictlyOneCharacter.ShouldBeTrue();

        await CreateService().ApproveByMaster(claim.GetId(), "принято");

        claim.ClaimStatus.ShouldBe(ClaimStatus.Approved);
        otherClaim.ClaimStatus.ShouldBe(ClaimStatus.DeclinedByMaster);
        otherClaim.MasterDeclinedDate.ShouldNotBeNull();

        SaveChangesCallCount.ShouldBe(1);

        // Порядок значим: сначала уведомление по утверждённой заявке, потом по автоотклонённой.
        SentNotifications.Count.ShouldBe(2);
        SentNotifications[0].ShouldBeOfType<ClaimSimpleChangedNotification>().ClaimId.ShouldBe(claim.GetId());
        SentNotifications[1].ShouldBeOfType<ClaimSimpleChangedNotification>().ClaimId.ShouldBe(otherClaim.GetId());
    }

    /// <summary>
    /// Заявка «на паузе» не конкурент утверждаемой (#5395): она остаётся в листе ожидания.
    /// </summary>
    [Fact]
    public async Task ApproveByMaster_WithStrictlyOneCharacter_KeepsOnHoldClaimsOfSamePlayer()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        var onHoldClaim = CreateClaim(ClaimStatus.OnHold, "Петя");
        mock.ProjectInfo.ClaimSettings.StrictlyOneCharacter.ShouldBeTrue();

        await CreateService().ApproveByMaster(claim.GetId(), "принято");

        claim.ClaimStatus.ShouldBe(ClaimStatus.Approved);
        onHoldClaim.ClaimStatus.ShouldBe(ClaimStatus.OnHold);
        SentNotifications.Count.ShouldBe(1);
    }

    /// <summary>
    /// Утверждение запрещено, если у игрока уже есть утверждённая или зарегистрированная заявка.
    /// Раньше автоотклонение переводило её в DeclinedByMaster, оставляя персонажу ApprovedClaimId,
    /// и страница персонажа падала (#6074).
    /// </summary>
    [Theory]
    [InlineData(ClaimStatus.Approved)]
    [InlineData(ClaimStatus.CheckedIn)]
    public async Task ApproveByMaster_WithStrictlyOneCharacter_WhenPlayerHasApprovedClaim_Throws_AndDoesNotSave(ClaimStatus approvedStatus)
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        var approvedClaim = mock.CreateApprovedClaim(mock.CreateCharacter("Петя"), mock.Player);
        approvedClaim.ClaimStatus = approvedStatus;
        mock.ReInitProjectInfo();
        mock.ProjectInfo.ClaimSettings.StrictlyOneCharacter.ShouldBeTrue();

        _ = await Should.ThrowAsync<OnlyOneApprovedClaimException>(
            () => CreateService().ApproveByMaster(claim.GetId(), "принято"));

        claim.ClaimStatus.ShouldBe(ClaimStatus.AddedByUser);
        approvedClaim.ClaimStatus.ShouldBe(approvedStatus);
        approvedClaim.Character.ApprovedClaimId.ShouldBe(approvedClaim.ClaimId);
        SaveChangesCallCount.ShouldBe(0);
        SentNotifications.ShouldBeEmpty();
    }

    [Fact]
    public async Task ApproveByMaster_WithManyCharactersAllowed_KeepsOtherPendingClaims()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        var otherClaim = CreateClaim(ClaimStatus.AddedByUser, "Петя");
        mock.Project.Details.EnableManyCharacters = true;
        mock.ReInitProjectInfo();

        await CreateService().ApproveByMaster(claim.GetId(), "принято");

        otherClaim.ClaimStatus.ShouldBe(ClaimStatus.AddedByUser);
        SentNotifications.Count.ShouldBe(1);
    }

    [Fact]
    public async Task ApproveByMaster_OfClaimToInvitationOnlySlot_CreatesInvitationOnlyCharacter()
    {
        var slot = mock.CreateSlot("Слот", slotLimit: 3);
        slot.IsAcceptingClaims = false;
        var claim = mock.CreateClaim(slot, mock.Player);
        claim.ClaimStatus = ClaimStatus.Discussed;
        mock.ReInitProjectInfo();

        await CreateService().ApproveByMaster(claim.GetId(), "принято");

        // Если заявку потом отклонят, игрок не должен суметь заявиться на освободившуюся роль сам.
        claim.Character.ShouldNotBe(slot);
        claim.Character.IsAcceptingClaims.ShouldBeFalse();
    }

    [Fact]
    public async Task ApproveByMaster_OfClaimToSlot_CreatesCharacterFromSlot()
    {
        var slot = mock.CreateSlot("Слот", slotLimit: 3);
        var claim = mock.CreateClaim(slot, mock.Player);
        claim.ClaimStatus = ClaimStatus.AddedByUser;
        var plot = mock.CreatePlotElement(slot);
        mock.ReInitProjectInfo();

        await CreateService().ApproveByMaster(claim.GetId(), "принято");

        claim.ClaimStatus.ShouldBe(ClaimStatus.Approved);

        var created = claim.Character;
        created.ShouldNotBe(slot);
        created.AutoCreated.ShouldBeTrue();
        created.OriginalCharacterSlot.ShouldBe(slot);
        created.CharacterType.ShouldBe(CharacterType.Player);
        created.CharacterSlotLimit.ShouldBeNull();
        created.ApprovedClaim.ShouldBe(claim);
        created.IsHot.ShouldBeFalse();

        slot.CharacterSlotLimit.ShouldBe(2);
        mock.Project.Characters.ShouldContain(created);

        // Новый персонаж наследует прямые привязки слота к сюжетам.
        plot.TargetCharacters.ShouldContain(created);

        SaveChangesCallCount.ShouldBe(1);
        SentNotifications.Count.ShouldBe(1);
    }

    [Fact]
    public async Task ApproveByMaster_OfClaimToExhaustedSlot_Throws_AndDoesNotSave()
    {
        var slot = mock.CreateSlot("Слот", slotLimit: 0);
        var claim = mock.CreateClaim(slot, mock.Player);
        claim.ClaimStatus = ClaimStatus.AddedByUser;
        mock.ReInitProjectInfo();

        _ = await Should.ThrowAsync<JoinRpgSlotLimitedException>(
            () => CreateService().ApproveByMaster(claim.GetId(), "принято"));

        claim.ClaimStatus.ShouldBe(ClaimStatus.AddedByUser);
        claim.Character.ShouldBe(slot);
        SaveChangesCallCount.ShouldBe(0);
        SentNotifications.ShouldBeEmpty();
    }

    #endregion

    #region Создание заявки

    /// <summary>
    /// Персонаж, на которого можно подать заявку, вместе с пустым слоем полей, построенным по
    /// актуальному снимку метаданных.
    /// </summary>
    private (Character Character, FieldLayerContainer Fields) CreateTarget(string name = "Вася")
    {
        var character = mock.CreateCharacter(name);
        mock.ReInitProjectInfo();
        return (character, FieldLayerContainer.Empty(mock.ProjectInfo));
    }

    /// <summary>
    /// То же, что <see cref="CreateTarget"/>, но шаблон без ограничения числа заявок — на него
    /// работает автоприём (#5645).
    /// </summary>
    private (Character Slot, FieldLayerContainer Fields) CreateSlotTarget(string name = "Шаблон")
    {
        var slot = mock.CreateSlot(name);
        mock.ReInitProjectInfo();
        return (slot, FieldLayerContainer.Empty(mock.ProjectInfo));
    }

    [Fact]
    public async Task AddClaimFromUser_CreatesClaim_SavesTwice_AndNotifiesOnce()
    {
        var (character, fields) = CreateTarget();

        var claimId = await CreateService(mock.Player.UserId)
            .AddClaimFromUser(character.GetId(), "хочу играть", fields, sensitiveDataAllowed: false);

        var claim = mock.Project.Claims.ShouldHaveSingleItem();
        claim.GetId().ShouldBe(claimId);
        claim.ClaimStatus.ShouldBe(ClaimStatus.AddedByUser);
        claim.PlayerUserId.ShouldBe(mock.Player.UserId);
        claim.Character.ShouldBe(character);
        claim.ResponsibleMasterUserId.ShouldBe(mock.Master.UserId);
        claim.Project.ShouldBe(mock.Project);

        var comment = claim.CommentDiscussion.Comments.ShouldHaveSingleItem();
        comment.ExtraAction.ShouldBe(CommentExtraAction.NewClaim);
        comment.IsCommentByPlayer.ShouldBeTrue();

        SaveChangesCallCount.ShouldBe(2);
        SentNotifications.Count.ShouldBe(1);
    }

    /// <summary>
    /// Сохранений ровно два, и это не формальность: комментарий обязан создаваться <b>между</b>
    /// ними. До первого сохранения у дискуссии <c>CommentDiscussionId == -1</c>, и комментарий,
    /// созданный раньше, уехал бы в несуществующую дискуссию. Тест ловит попытку «схлопнуть» два
    /// сохранения в одно.
    /// </summary>
    [Fact]
    public async Task AddClaimFromUser_CreatesCommentBetweenTwoSaves()
    {
        var (character, fields) = CreateTarget();

        var commentsAtSave = new List<int>();
        OnSaveChanges = _ => commentsAtSave.Add(
            mock.Project.Claims.Sum(claim => claim.CommentDiscussion.Comments.Count));

        _ = await CreateService(mock.Player.UserId)
            .AddClaimFromUser(character.GetId(), "хочу играть", fields, sensitiveDataAllowed: false);

        commentsAtSave.ShouldBe([0, 1]);
    }

    /// <summary>
    /// Разрешение на чувствительные данные запоминается, только если проект его вообще спрашивает.
    /// </summary>
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public async Task AddClaimFromUser_StoresSensitiveDataPermission(
        bool sensitiveDataAllowed, bool projectRequiresSensitiveData, bool expected)
    {
        mock.Project.Details.RequirePassport = projectRequiresSensitiveData
            ? MandatoryStatus.Required
            : MandatoryStatus.Optional;
        var (character, fields) = CreateTarget();

        _ = await CreateService(mock.Player.UserId)
            .AddClaimFromUser(character.GetId(), "хочу играть", fields, sensitiveDataAllowed);

        mock.Project.Claims.ShouldHaveSingleItem().PlayerAllowedSenstiveData.ShouldBe(expected);
    }

    [Fact]
    public async Task AddClaimFromMaster_CreatesClaimForGivenPlayer_SavesTwice_AndNotifiesOnce()
    {
        var (character, fields) = CreateTarget();

        var claimId = await CreateService()
            .AddClaimFromMaster(character.GetId(), mock.Player.GetId(), "приглашаю", fields);

        var claim = mock.Project.Claims.ShouldHaveSingleItem();
        claim.GetId().ShouldBe(claimId);
        claim.ClaimStatus.ShouldBe(ClaimStatus.AddedByMaster);

        // Заявка оформляется на игрока, а не на мастера, который её создал.
        claim.PlayerUserId.ShouldBe(mock.Player.UserId);
        claim.PlayerUserId.ShouldNotBe(mock.Master.UserId);

        // Мастер не может дать разрешение на чувствительные данные от имени игрока.
        claim.PlayerAllowedSenstiveData.ShouldBeFalse();

        var comment = claim.CommentDiscussion.Comments.ShouldHaveSingleItem();
        comment.ExtraAction.ShouldBe(CommentExtraAction.NewClaim);
        comment.IsCommentByPlayer.ShouldBeFalse();

        SaveChangesCallCount.ShouldBe(2);
        SentNotifications.Count.ShouldBe(1);
    }

    [Fact]
    public async Task AddClaimFromMaster_WithoutManageClaims_Throws_AndDoesNotSave()
    {
        var (character, fields) = CreateTarget();

        _ = await Should.ThrowAsync<NoAccessToProjectException>(
            () => CreateService(mock.Player.UserId)
                .AddClaimFromMaster(character.GetId(), mock.Player.GetId(), "приглашаю", fields));

        mock.Project.Claims.ShouldBeEmpty();
        SaveChangesCallCount.ShouldBe(0);
        SentNotifications.ShouldBeEmpty();
    }

    /// <summary>
    /// Закрытый приём заявок — причина с <c>MasterCanOverride</c>: игрока она останавливает,
    /// мастера нет.
    /// </summary>
    [Fact]
    public async Task AddClaimFromUser_WhenProjectClaimsClosed_Throws_AndDoesNotSave()
    {
        mock.Project.IsAcceptingClaims = false;
        var (character, fields) = CreateTarget();

        _ = await Should.ThrowAsync<ClaimTargetIsNotAcceptingClaims>(
            () => CreateService(mock.Player.UserId)
                .AddClaimFromUser(character.GetId(), "хочу играть", fields, sensitiveDataAllowed: false));

        mock.Project.Claims.ShouldBeEmpty();
        SaveChangesCallCount.ShouldBe(0);
        SentNotifications.ShouldBeEmpty();
    }

    [Fact]
    public async Task AddClaimFromMaster_WhenProjectClaimsClosed_StillCreatesClaim()
    {
        mock.Project.IsAcceptingClaims = false;
        var (character, fields) = CreateTarget();

        _ = await CreateService()
            .AddClaimFromMaster(character.GetId(), mock.Player.GetId(), "приглашаю", fields);

        mock.Project.Claims.ShouldHaveSingleItem().ClaimStatus.ShouldBe(ClaimStatus.AddedByMaster);
        SaveChangesCallCount.ShouldBe(2);
    }

    // Лимит шаблона мастер обходит (#4743): заявка создаётся, а принять её можно будет, когда лимит поднимут.
    [Fact]
    public async Task AddClaimFromMaster_ToExhaustedSlot_CreatesClaim()
    {
        var slot = mock.CreateSlot("Шаблон");
        slot.CharacterSlotLimit = 0;
        mock.ReInitProjectInfo();
        var fields = FieldLayerContainer.Empty(mock.ProjectInfo);

        _ = await CreateService()
            .AddClaimFromMaster(slot.GetId(), mock.Player.GetId(), "приглашаю", fields);

        mock.Project.Claims.ShouldHaveSingleItem().ClaimStatus.ShouldBe(ClaimStatus.AddedByMaster);
        slot.CharacterSlotLimit.ShouldBe(0);
    }

    /// <summary>
    /// Занятость роли мастер обойти не может — у этой причины <c>MasterCanOverride == false</c>.
    /// </summary>
    [Fact]
    public async Task AddClaimFromMaster_ToBusyCharacter_Throws_AndDoesNotSave()
    {
        var character = mock.CreateCharacter("Вася");
        _ = mock.CreateApprovedClaim(character, mock.Master);
        mock.ReInitProjectInfo();
        var fields = FieldLayerContainer.Empty(mock.ProjectInfo);

        _ = await Should.ThrowAsync<ClaimTargetIsNotAcceptingClaims>(
            () => CreateService()
                .AddClaimFromMaster(character.GetId(), mock.Player.GetId(), "приглашаю", fields));

        SaveChangesCallCount.ShouldBe(0);
        SentNotifications.ShouldBeEmpty();
    }

    /// <summary>
    /// Вторая заявка того же игрока на того же персонажа не создаётся.
    /// </summary>
    [Fact]
    public async Task AddClaimFromUser_WhenAlreadySent_Throws_AndDoesNotSave()
    {
        var character = mock.CreateCharacter("Вася");
        var existing = mock.CreateClaim(character, mock.Player);
        existing.ClaimStatus = ClaimStatus.AddedByUser;
        mock.ReInitProjectInfo();
        var fields = FieldLayerContainer.Empty(mock.ProjectInfo);

        _ = await Should.ThrowAsync<ClaimAlreadyPresentException>(
            () => CreateService(mock.Player.UserId)
                .AddClaimFromUser(character.GetId(), "ещё раз", fields, sensitiveDataAllowed: false));

        mock.Project.Claims.ShouldHaveSingleItem().ShouldBe(existing);
        SaveChangesCallCount.ShouldBe(0);
        SentNotifications.ShouldBeEmpty();
    }

    /// <summary>
    /// Повторная отправка формы (#6346): на шаблон правило «заявка уже подана» не действует,
    /// поэтому дубль отсекается по свежести — заявка того же игрока, созданная только что,
    /// означает повторную отправку, а не вторую роль.
    /// </summary>
    [Fact]
    public async Task AddClaimFromUser_ToSlot_WhenRecentClaimExists_Throws_AndDoesNotSave()
    {
        mock.Project.Details.EnableManyCharacters = true;
        var (slot, fields) = CreateSlotTarget();
        var existing = mock.CreateClaim(slot, mock.Player);
        existing.ClaimStatus = ClaimStatus.AddedByUser;
        mock.ReInitProjectInfo();

        _ = await Should.ThrowAsync<ClaimAlreadyPresentException>(
            () => CreateService(mock.Player.UserId)
                .AddClaimFromUser(slot.GetId(), "ещё раз", fields, sensitiveDataAllowed: false));

        mock.Project.Claims.ShouldHaveSingleItem().ShouldBe(existing);
        SaveChangesCallCount.ShouldBe(0);
        SentNotifications.ShouldBeEmpty();
    }

    /// <summary>
    /// Вторая заявка на тот же шаблон спустя время — легальная «ещё одна роль» (например, второе
    /// мероприятие на конвенте), а не дубль: окно дедупликации её не накрывает.
    /// </summary>
    [Fact]
    public async Task AddClaimFromUser_ToSlot_WhenPreviousClaimIsOld_CreatesSecondClaim()
    {
        mock.Project.Details.EnableManyCharacters = true;
        var (slot, fields) = CreateSlotTarget();
        var existing = mock.CreateClaim(slot, mock.Player);
        existing.ClaimStatus = ClaimStatus.AddedByUser;
        existing.CreateDate = DateTime.UtcNow.AddMinutes(-11);
        mock.ReInitProjectInfo();

        var claimId = await CreateService(mock.Player.UserId)
            .AddClaimFromUser(slot.GetId(), "хочу ещё одну роль", fields, sensitiveDataAllowed: false);

        mock.Project.Claims.Count.ShouldBe(2);
        mock.Project.Claims.ShouldContain(c => c.ClaimId == claimId.ClaimId && c.ClaimId != existing.ClaimId);
    }

    /// <summary>
    /// Заявка со шаблона при автоприёме в том же запросе переезжает на созданного из шаблона
    /// персонажа — повторная отправка всё равно дубль и отсекается по исходному шаблону.
    /// </summary>
    [Fact]
    public async Task AddClaimFromUser_ToSlot_WhenRecentClaimMovedToDerivedCharacter_Throws_AndDoesNotSave()
    {
        mock.Project.Details.EnableManyCharacters = true;
        var (slot, fields) = CreateSlotTarget();
        var derived = mock.CreateCharacter("Создан из шаблона");
        derived.OriginalCharacterSlot = slot;
        var existing = mock.CreateClaim(derived, mock.Player);
        existing.ClaimStatus = ClaimStatus.Approved;
        mock.ReInitProjectInfo();

        _ = await Should.ThrowAsync<ClaimAlreadyPresentException>(
            () => CreateService(mock.Player.UserId)
                .AddClaimFromUser(slot.GetId(), "ещё раз", fields, sensitiveDataAllowed: false));

        mock.Project.Claims.ShouldHaveSingleItem().ShouldBe(existing);
        SaveChangesCallCount.ShouldBe(0);
        SentNotifications.ShouldBeEmpty();
    }

    /// <summary>Свежая заявка другого игрока на тот же шаблон — не дубль.</summary>
    [Fact]
    public async Task AddClaimFromUser_ToSlot_WhenOtherPlayerHasRecentClaim_CreatesClaim()
    {
        mock.Project.Details.EnableManyCharacters = true;
        var (slot, fields) = CreateSlotTarget();
        var otherPlayer = new User { UserId = 42, PrefferedName = "Другой игрок", Claims = new HashSet<Claim>() };
        _ = mock.CreateClaim(slot, otherPlayer);
        mock.ReInitProjectInfo();

        var claimId = await CreateService(mock.Player.UserId)
            .AddClaimFromUser(slot.GetId(), "хочу играть", fields, sensitiveDataAllowed: false);

        mock.Project.Claims.Count.ShouldBe(2);
        mock.Project.Claims.ShouldContain(c => c.ClaimId == claimId.ClaimId);
    }

    /// <summary>Своя свежая, но уже отозванная заявка повторную подачу не блокирует.</summary>
    [Fact]
    public async Task AddClaimFromUser_ToSlot_WhenOwnRecentClaimDeclined_CreatesClaim()
    {
        mock.Project.Details.EnableManyCharacters = true;
        var (slot, fields) = CreateSlotTarget();
        var existing = mock.CreateClaim(slot, mock.Player);
        existing.ClaimStatus = ClaimStatus.DeclinedByUser;
        mock.ReInitProjectInfo();

        var claimId = await CreateService(mock.Player.UserId)
            .AddClaimFromUser(slot.GetId(), "передумал, хочу играть", fields, sensitiveDataAllowed: false);

        mock.Project.Claims.Count.ShouldBe(2);
        mock.Project.Claims.ShouldContain(c => c.ClaimId == claimId.ClaimId);
    }

    /// <summary>
    /// Свежая заявка-приглашение от мастера (<see cref="ClaimStatus.AddedByMaster"/>) создана не
    /// игроком и его собственную подачу не блокирует.
    /// </summary>
    [Fact]
    public async Task AddClaimFromUser_ToSlot_WhenFreshMasterInviteExists_CreatesClaim()
    {
        mock.Project.Details.EnableManyCharacters = true;
        var (slot, fields) = CreateSlotTarget();
        var invite = mock.CreateClaim(slot, mock.Player);
        invite.ClaimStatus = ClaimStatus.AddedByMaster;
        mock.ReInitProjectInfo();

        var claimId = await CreateService(mock.Player.UserId)
            .AddClaimFromUser(slot.GetId(), "хочу играть", fields, sensitiveDataAllowed: false);

        mock.Project.Claims.Count.ShouldBe(2);
        mock.Project.Claims.ShouldContain(c => c.ClaimId == claimId.ClaimId);
    }

    #endregion

    #region Автоприём

    /// <summary>
    /// Автоприём — отдельная операция ПОСЛЕ создания заявки, а не вложенная в него (ADR014, §7).
    /// Проверяем именно это: оба сохранения создания и уведомление о новой заявке идут раньше
    /// собственного сохранения и уведомления автоприёма.
    /// </summary>
    [Fact]
    public async Task AddClaimFromUser_WithAutoAccept_ApprovesAfterCreationCompleted()
    {
        mock.Project.Details.AutoAcceptClaims = true;
        var (slot, fields) = CreateSlotTarget();

        var claimId = await CreateService(mock.Player.UserId)
            .AddClaimFromUser(slot.GetId(), "хочу играть", fields, sensitiveDataAllowed: false);

        var claim = mock.Project.Claims.ShouldHaveSingleItem();
        claim.GetId().ShouldBe(claimId);
        claim.ClaimStatus.ShouldBe(ClaimStatus.Approved);

        // Принятая заявка на шаблон переезжает на нового персонажа, созданного из шаблона.
        var created = claim.Character;
        created.ShouldNotBe(slot);
        created.OriginalCharacterSlot.ShouldBe(slot);
        created.CharacterType.ShouldBe(CharacterType.Player);
        created.ApprovedClaim.ShouldBe(claim);

        // Создание заявки — два сохранения (ADR014), автоприём добавляет третье строго после них.
        SaveChangesCallCount.ShouldBe(3);

        // Сначала уведомление о новой заявке, только потом — об утверждении.
        SentNotifications.Count.ShouldBe(2);

        // Утверждает ответственный мастер, а не подавший заявку игрок, и подмена снимается.
        impersonateAccessor.Impersonated.ShouldBe([mock.Master.GetId()]);
        impersonateAccessor.StopCount.ShouldBe(1);
    }

    /// <summary>
    /// Если проект требует доступ к чувствительным данным, а игрок его не дал, автоприём молчит:
    /// отсутствие доступа — блокирующая проблема (см. ClaimContactsMissingFilter в Domain.Test).
    /// </summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task AddClaimFromUser_WhenSensitiveDataRequired_AutoApprovesOnlyIfAllowed(
        bool sensitiveDataAllowed, bool expectedAutoApprove)
    {
        mock.Project.Details.AutoAcceptClaims = true;
        mock.Project.Details.RequirePassport = MandatoryStatus.Required;
        var (slot, fields) = CreateSlotTarget();
        var validator = FixedValidator(
            sensitiveDataAllowed ? [] : [new ClaimProblem(ClaimProblemType.SensitiveDataNotAllowed, ProblemSeverity.Warning)]);

        _ = await CreateService(mock.Player.UserId, validator)
            .AddClaimFromUser(slot.GetId(), "хочу играть", fields, sensitiveDataAllowed);

        impersonateAccessor.Impersonated.Count.ShouldBe(expectedAutoApprove ? 1 : 0);
        SaveChangesCallCount.ShouldBe(expectedAutoApprove ? 3 : 2);
    }

    /// <summary>
    /// Автоприём — только для заявок на шаблон (#5645). Заявку на конкретного персонажа мастер
    /// принимает сам, даже если в проекте автоприём включён.
    /// </summary>
    [Fact]
    public async Task AddClaimFromUser_ToRegularCharacter_WithAutoAccept_DoesNotApprove()
    {
        mock.Project.Details.AutoAcceptClaims = true;
        var (character, fields) = CreateTarget();

        _ = await CreateService(mock.Player.UserId)
            .AddClaimFromUser(character.GetId(), "хочу играть", fields, sensitiveDataAllowed: false);

        var claim = character.Claims.ShouldHaveSingleItem();
        claim.ClaimStatus.ShouldBe(ClaimStatus.AddedByUser);
        character.ApprovedClaim.ShouldBeNull();
        SaveChangesCallCount.ShouldBe(2);
        SentNotifications.Count.ShouldBe(1);
        impersonateAccessor.Impersonated.ShouldBeEmpty();
    }

    [Fact]
    public async Task AddClaimFromUser_WithoutAutoAccept_DoesNotApprove()
    {
        var (slot, fields) = CreateSlotTarget();

        _ = await CreateService(mock.Player.UserId)
            .AddClaimFromUser(slot.GetId(), "хочу играть", fields, sensitiveDataAllowed: false);

        impersonateAccessor.Impersonated.ShouldBeEmpty();
        SaveChangesCallCount.ShouldBe(2);
    }

    #endregion

    #region AcceptInvitation

    [Fact]
    public async Task AcceptInvitation_MovesToDiscussed_SavesOnce_AndNotifiesOnce()
    {
        var claim = CreateClaim(ClaimStatus.AddedByMaster);

        await CreateService(mock.Player.UserId)
            .AcceptInvitation(claim.GetId(), "согласен", sensitiveDataAllowed: false);

        claim.ClaimStatus.ShouldBe(ClaimStatus.Discussed);
        claim.CommentDiscussion.Comments.ShouldHaveSingleItem()
            .ExtraAction.ShouldBe(CommentExtraAction.InvitationAcceptedByPlayer);
        SaveChangesCallCount.ShouldBe(1);
        SentNotifications.Count.ShouldBe(1);
    }

    /// <summary>
    /// Принять можно только приглашение мастера. Проверка именно такая — своя, а не через таблицу
    /// переходов статусов.
    /// </summary>
    [Fact]
    public async Task AcceptInvitation_OfClaimAddedByPlayer_Throws_AndDoesNotSave()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);

        _ = await Should.ThrowAsync<ClaimWrongStatusException>(
            () => CreateService(mock.Player.UserId)
                .AcceptInvitation(claim.GetId(), "согласен", sensitiveDataAllowed: false));

        claim.ClaimStatus.ShouldBe(ClaimStatus.AddedByUser);
        SaveChangesCallCount.ShouldBe(0);
        SentNotifications.ShouldBeEmpty();
    }

    [Fact]
    public async Task AcceptInvitation_ByMaster_Throws_AndDoesNotSave()
    {
        var claim = CreateClaim(ClaimStatus.AddedByMaster);

        _ = await Should.ThrowAsync<PlayerOnlyException>(
            () => CreateService().AcceptInvitation(claim.GetId(), "согласен", sensitiveDataAllowed: false));

        SaveChangesCallCount.ShouldBe(0);
        SentNotifications.ShouldBeEmpty();
    }

    /// <summary>Разрешение запоминается, только если проект его вообще спрашивает.</summary>
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public async Task AcceptInvitation_StoresSensitiveDataPermission(
        bool sensitiveDataAllowed, bool projectRequiresSensitiveData, bool expected)
    {
        mock.Project.Details.RequirePassport = projectRequiresSensitiveData
            ? MandatoryStatus.Required
            : MandatoryStatus.Optional;
        var claim = CreateClaim(ClaimStatus.AddedByMaster);

        await CreateService(mock.Player.UserId)
            .AcceptInvitation(claim.GetId(), "согласен", sensitiveDataAllowed);

        claim.PlayerAllowedSenstiveData.ShouldBe(expected);
    }

    [Fact]
    public async Task AcceptInvitation_WithAutoAccept_ApprovesAfterNotification()
    {
        mock.Project.Details.AutoAcceptClaims = true;
        var claim = CreateClaim(ClaimStatus.AddedByMaster, toSlot: true);

        await CreateService(mock.Player.UserId)
            .AcceptInvitation(claim.GetId(), "согласен", sensitiveDataAllowed: false);

        claim.ClaimStatus.ShouldBe(ClaimStatus.Approved);

        // Принятие приглашения — одно сохранение и одно уведомление; автоприём добавляет свои
        // строго после них.
        SaveChangesCallCount.ShouldBe(2);
        SentNotifications.Count.ShouldBe(2);
        impersonateAccessor.Impersonated.ShouldBe([mock.Master.GetId()]);
    }

    /// <summary>
    /// Мастер вправе пригласить игрока в шаблон сверх лимита (#4743), а принять такую заявку нельзя.
    /// Автоприём не должен на этом падать: приглашение уже принято и сохранено, и ошибка игроку
    /// была бы ложной. Заявка остаётся в обсуждении, пока мастер не поднимет лимит. Исчерпанный
    /// лимит — блокирующая проблема (см. ExhaustedSlotFilter в Domain.Test).
    /// </summary>
    [Fact]
    public async Task AcceptInvitation_ToExhaustedSlot_WithAutoAccept_LeavesClaimDiscussed()
    {
        mock.Project.Details.AutoAcceptClaims = true;
        var claim = CreateClaim(ClaimStatus.AddedByMaster, toSlot: true);
        claim.Character.CharacterSlotLimit = 0;
        var validator = FixedValidator(
            [new ClaimProblem(ClaimProblemType.SlotExhausted, ProblemSeverity.Warning)]);

        await CreateService(mock.Player.UserId, validator)
            .AcceptInvitation(claim.GetId(), "согласен", sensitiveDataAllowed: false);

        claim.ClaimStatus.ShouldBe(ClaimStatus.Discussed);
        SaveChangesCallCount.ShouldBe(1);
        impersonateAccessor.Impersonated.ShouldBeEmpty();
    }

    #endregion

    #region AllowSensitiveData

    [Fact]
    public async Task AllowSensitiveData_SetsFlag_SavesOnce_AndSendsNothing()
    {
        var claim = CreateClaim(ClaimStatus.AddedByMaster);

        await CreateService(mock.Player.UserId).AllowSensitiveData(claim.GetId());

        claim.PlayerAllowedSenstiveData.ShouldBeTrue();
        claim.ClaimStatus.ShouldBe(ClaimStatus.Discussed);
        claim.CommentDiscussion.Comments.ShouldBeEmpty();
        SaveChangesCallCount.ShouldBe(1);
        SentNotifications.ShouldBeEmpty();
    }

    [Fact]
    public async Task AllowSensitiveData_ByMaster_Throws_AndDoesNotSave()
    {
        var claim = CreateClaim(ClaimStatus.AddedByMaster);

        _ = await Should.ThrowAsync<PlayerOnlyException>(
            () => CreateService().AllowSensitiveData(claim.GetId()));

        claim.PlayerAllowedSenstiveData.ShouldBeFalse();
        SaveChangesCallCount.ShouldBe(0);
    }

    /// <summary>
    /// Доступ к паспорту мог быть единственным, что удерживало автоприём. Как только игрок его дал,
    /// заявка принимается — отдельной операцией ПОСЛЕ сохранения самого разрешения.
    /// </summary>
    [Fact]
    public async Task AllowSensitiveData_WithAutoAccept_ApprovesAfterFlagSaved()
    {
        mock.Project.Details.AutoAcceptClaims = true;
        mock.Project.Details.RequirePassport = MandatoryStatus.Required;
        var claim = CreateClaim(ClaimStatus.AddedByUser, toSlot: true);

        await CreateService(mock.Player.UserId).AllowSensitiveData(claim.GetId());

        claim.PlayerAllowedSenstiveData.ShouldBeTrue();
        claim.ClaimStatus.ShouldBe(ClaimStatus.Approved);
        claim.Character.ApprovedClaim.ShouldBe(claim);

        // Разрешение — одно сохранение и ноль уведомлений; автоприём добавляет свои строго после.
        SaveChangesCallCount.ShouldBe(2);
        SentNotifications.Count.ShouldBe(1);

        // Утверждает ответственный мастер, а не игрок, и подмена снимается.
        impersonateAccessor.Impersonated.ShouldBe([mock.Master.GetId()]);
        impersonateAccessor.StopCount.ShouldBe(1);
    }

    /// <summary>
    /// Уже принятую заявку принимать нечего. Без проверки статуса автоприём бросил бы
    /// <see cref="ClaimWrongStatusException"/> и разрешение доступа упало бы на ровном месте.
    /// </summary>
    [Theory]
    [InlineData(ClaimStatus.Approved)]
    [InlineData(ClaimStatus.CheckedIn)]
    [InlineData(ClaimStatus.DeclinedByMaster)]
    [InlineData(ClaimStatus.OnHold)]
    public async Task AllowSensitiveData_WithAutoAccept_DoesNotApproveClaimInWrongStatus(ClaimStatus status)
    {
        mock.Project.Details.AutoAcceptClaims = true;
        mock.Project.Details.RequirePassport = MandatoryStatus.Required;
        var claim = CreateClaim(status, toSlot: true);

        await CreateService(mock.Player.UserId).AllowSensitiveData(claim.GetId());

        claim.PlayerAllowedSenstiveData.ShouldBeTrue();
        claim.ClaimStatus.ShouldBe(status);
        SaveChangesCallCount.ShouldBe(1);
        SentNotifications.ShouldBeEmpty();
        impersonateAccessor.Impersonated.ShouldBeEmpty();
    }

    /// <summary>
    /// Утверждённая заявка на другого персонажа при «строго один персонаж» блокирует автоприём,
    /// но разрешение доступа не должно из-за этого падать (#6074).
    /// </summary>
    [Fact]
    public async Task AllowSensitiveData_WithAutoAccept_WhenPlayerHasApprovedClaim_SkipsApprove()
    {
        mock.Project.Details.AutoAcceptClaims = true;
        mock.Project.Details.RequirePassport = MandatoryStatus.Required;
        var approvedClaim = mock.CreateApprovedClaim(mock.CreateCharacter("Петя"), mock.Player);
        var claim = CreateClaim(ClaimStatus.AddedByUser, toSlot: true);

        await CreateService(mock.Player.UserId).AllowSensitiveData(claim.GetId());

        claim.PlayerAllowedSenstiveData.ShouldBeTrue();
        claim.ClaimStatus.ShouldBe(ClaimStatus.AddedByUser);
        approvedClaim.ClaimStatus.ShouldBe(ClaimStatus.Approved);
        SaveChangesCallCount.ShouldBe(1);
        impersonateAccessor.StopCount.ShouldBe(1);
    }

    [Fact]
    public async Task AllowSensitiveData_WithoutAutoAccept_DoesNotApprove()
    {
        mock.Project.Details.RequirePassport = MandatoryStatus.Required;
        var claim = CreateClaim(ClaimStatus.AddedByUser, toSlot: true);

        await CreateService(mock.Player.UserId).AllowSensitiveData(claim.GetId());

        claim.ClaimStatus.ShouldBe(ClaimStatus.AddedByUser);
        SaveChangesCallCount.ShouldBe(1);
        impersonateAccessor.Impersonated.ShouldBeEmpty();
    }

    /// <summary>
    /// Разрешение доступа к паспорту по заявке на обычного персонажа автоприём не запускает:
    /// он работает только для заявок на шаблон (#5645).
    /// </summary>
    [Fact]
    public async Task AllowSensitiveData_ToRegularCharacter_WithAutoAccept_DoesNotApprove()
    {
        mock.Project.Details.AutoAcceptClaims = true;
        mock.Project.Details.RequirePassport = MandatoryStatus.Required;
        var claim = CreateClaim(ClaimStatus.AddedByUser);

        await CreateService(mock.Player.UserId).AllowSensitiveData(claim.GetId());

        claim.PlayerAllowedSenstiveData.ShouldBeTrue();
        claim.ClaimStatus.ShouldBe(ClaimStatus.AddedByUser);
        SaveChangesCallCount.ShouldBe(1);
        SentNotifications.ShouldBeEmpty();
        impersonateAccessor.Impersonated.ShouldBeEmpty();
    }

    #endregion

    #region SetResponsible

    [Fact]
    public async Task SetResponsible_ToAnotherMaster_ChangesAndNotifies()
    {
        var newMaster = mock.CreateMaster();
        var claim = CreateClaim(ClaimStatus.AddedByUser);

        await CreateService().SetResponsible(claim.GetId(), newMaster.GetId());

        claim.ResponsibleMasterUserId.ShouldBe(newMaster.UserId);
        claim.CommentDiscussion.Comments.ShouldHaveSingleItem()
            .ExtraAction.ShouldBe(CommentExtraAction.ChangeResponsible);

        SaveChangesCallCount.ShouldBe(1);
        SentNotifications.ShouldHaveSingleItem()
            .ShouldBeOfType<ClaimSimpleChangedNotification>()
            .OldResponsibleMaster.ShouldBe(mock.Master.GetId());
    }

    /// <summary>
    /// Назначение ответственным того же мастера — не операция: ни сохранения, ни уведомления.
    /// До миграции это был ранний <c>return</c> до мутации, и поведение сохранено.
    /// </summary>
    [Fact]
    public async Task SetResponsible_ToSameMaster_DoesNothing()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);

        await CreateService().SetResponsible(claim.GetId(), mock.Master.GetId());

        SaveChangesCallCount.ShouldBe(0);
        SentNotifications.ShouldBeEmpty();
        claim.CommentDiscussion.Comments.ShouldBeEmpty();
    }

    /// <summary>Ответственным можно назначить только мастера проекта.</summary>
    [Fact]
    public async Task SetResponsible_ToNonMaster_Throws_AndDoesNotSave()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);

        _ = await Should.ThrowAsync<NoAccessToProjectException>(
            () => CreateService().SetResponsible(claim.GetId(), mock.Player.GetId()));

        claim.ResponsibleMasterUserId.ShouldBe(mock.Master.UserId);
        SaveChangesCallCount.ShouldBe(0);
        SentNotifications.ShouldBeEmpty();
    }

    [Fact]
    public async Task SetResponsible_ByPlayer_Throws_AndDoesNotSave()
    {
        var newMaster = mock.CreateMaster();
        var claim = CreateClaim(ClaimStatus.AddedByUser);

        _ = await Should.ThrowAsync<NoAccessToProjectException>(
            () => CreateService(mock.Player.UserId).SetResponsible(claim.GetId(), newMaster.GetId()));

        claim.ResponsibleMasterUserId.ShouldBe(mock.Master.UserId);
        SaveChangesCallCount.ShouldBe(0);
    }

    #endregion

    #region AddComment

    /// <summary>
    /// Заявка чужого игрока: <c>mock.Player</c> для неё — посторонний, но моку известен, поэтому
    /// годится в качестве «пользователя без прав».
    /// </summary>
    private Claim CreateClaimOfAnotherPlayer()
    {
        var otherPlayer = new User
        {
            UserId = 777,
            PrefferedName = "Чужой игрок",
            Email = "stranger@example.com",
            Claims = [],
        };
        var character = mock.CreateCharacter("Чужой");
        var claim = mock.CreateClaim(character, otherPlayer);
        claim.ClaimStatus = ClaimStatus.AddedByUser;
        mock.ReInitProjectInfo();
        return claim;
    }

    [Fact]
    public async Task AddComment_ByMaster_AddsComment_SavesOnce_AndNotifiesOnce()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);

        await CreateService().AddComment(
            claim.GetId(), parentCommentId: null, isVisibleToPlayer: true, "как дела?");

        var comment = claim.CommentDiscussion.Comments.ShouldHaveSingleItem();
        comment.IsVisibleToPlayer.ShouldBeTrue();
        comment.Parent.ShouldBeNull();

        // Мастер ответил на поданную заявку видимым комментарием — заявка уходит в обсуждение.
        claim.ClaimStatus.ShouldBe(ClaimStatus.Discussed);

        SaveChangesCallCount.ShouldBe(1);
        SentNotifications.Count.ShouldBe(1);
    }

    [Fact]
    public async Task AddComment_ByPlayer_IsPlayerChange()
    {
        var claim = CreateClaim(ClaimStatus.AddedByMaster);

        await CreateService(mock.Player.UserId).AddComment(
            claim.GetId(), parentCommentId: null, isVisibleToPlayer: true, "согласен");

        claim.CommentDiscussion.Comments.ShouldHaveSingleItem().IsCommentByPlayer.ShouldBeTrue();
        claim.ClaimStatus.ShouldBe(ClaimStatus.Discussed);
        SentNotifications.ShouldHaveSingleItem()
            .ShouldBeOfType<ClaimSimpleChangedNotification>()
            .ClaimOperationType.ShouldBe(ClaimOperationType.PlayerChange);
    }

    /// <summary>
    /// Мастер в собственной заявке — и мастер, и игрок. Видимость выбирает он сам: раньше скрытый
    /// комментарий молча сохранялся видимым.
    /// </summary>
    [Theory]
    [InlineData(true, ClaimOperationType.PlayerChange, ClaimStatus.Discussed)]
    [InlineData(false, ClaimOperationType.MasterSecretChange, ClaimStatus.AddedByMaster)]
    public async Task AddComment_ByMasterToOwnClaim_RespectsVisibility(
        bool isVisibleToPlayer, ClaimOperationType expectedOperation, ClaimStatus expectedStatus)
    {
        var claim = CreateMastersOwnClaim(ClaimStatus.AddedByMaster);

        await CreateService().AddComment(claim.GetId(), parentCommentId: null, isVisibleToPlayer, "заметка");

        claim.CommentDiscussion.Comments.ShouldHaveSingleItem().IsVisibleToPlayer.ShouldBe(isVisibleToPlayer);
        claim.ClaimStatus.ShouldBe(expectedStatus);

        // Скрытая заметка — не ответ игрока: по этим отметкам списки решают, чей комментарий последний.
        (claim.LastPlayerCommentAt is not null).ShouldBe(isVisibleToPlayer);
        (claim.LastMasterCommentAt is not null).ShouldBe(!isVisibleToPlayer);
        claim.LastVisibleMasterCommentAt.ShouldBeNull();

        SentNotifications.ShouldHaveSingleItem()
            .ShouldBeOfType<ClaimSimpleChangedNotification>()
            .ClaimOperationType.ShouldBe(expectedOperation);
    }

    /// <summary>
    /// Раньше такой ответ считался видимым и потому отклонялся.
    /// </summary>
    [Fact]
    public async Task AddComment_SecretReplyToHiddenComment_InMastersOwnClaim_Works()
    {
        var claim = CreateMastersOwnClaim(ClaimStatus.Discussed);
        var hidden = mock.CreateComment(claim, "только для мастеров", isVisibleToPlayer: false);

        await CreateService().AddComment(
            claim.GetId(), hidden.CommentId, isVisibleToPlayer: false, "отвечаю");

        var reply = claim.CommentDiscussion.Comments.Last();
        reply.Parent.ShouldBe(hidden);
        reply.IsVisibleToPlayer.ShouldBeFalse();
        SaveChangesCallCount.ShouldBe(1);
    }

    /// <summary>
    /// Скрыть комментарий может только мастер: операция отказывает, а не делает его видимым.
    /// </summary>
    [Fact]
    public async Task AddComment_HiddenByPlayer_Throws_AndDoesNotSave()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);

        _ = await Should.ThrowAsync<NoAccessToProjectException>(
            () => CreateService(mock.Player.UserId).AddComment(
                claim.GetId(), parentCommentId: null, isVisibleToPlayer: false, "спрячьте от меня"));

        SaveChangesCallCount.ShouldBe(0);
        SentNotifications.ShouldBeEmpty();
    }

    private Claim CreateMastersOwnClaim(ClaimStatus status)
    {
        var claim = mock.CreateClaim(mock.CreateCharacter("Мастерский"), mock.Master);
        claim.ClaimStatus = status;
        mock.ReInitProjectInfo();
        return claim;
    }

    /// <summary>
    /// Единственная claim-операция, разрешённая в архивном проекте (ADR014): обсуждение игры
    /// продолжается после её конца, и форма комментария в UI намеренно не спрятана. Тест держит
    /// это решение — иначе <c>MustBeActive</c> уедет сюда вместе со следующей правкой.
    /// </summary>
    [Fact]
    public async Task AddComment_InArchivedProject_StillWorks()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        mock.Project.Active = false;
        mock.Project.IsAcceptingClaims = false;
        mock.ReInitProjectInfo();

        await CreateService().AddComment(
            claim.GetId(), parentCommentId: null, isVisibleToPlayer: true, "игра кончилась, обсудим");

        claim.CommentDiscussion.Comments.ShouldHaveSingleItem();
        SaveChangesCallCount.ShouldBe(1);
        SentNotifications.Count.ShouldBe(1);
    }

    [Fact]
    public async Task AddComment_ByStranger_Throws_AndDoesNotSave()
    {
        var claim = CreateClaimOfAnotherPlayer();

        _ = await Should.ThrowAsync<NoAccessToProjectException>(
            () => CreateService(mock.Player.UserId).AddComment(
                claim.GetId(), parentCommentId: null, isVisibleToPlayer: true, "а вот и я"));

        claim.CommentDiscussion.Comments.ShouldBeEmpty();
        SaveChangesCallCount.ShouldBe(0);
        SentNotifications.ShouldBeEmpty();
    }

    /// <summary>
    /// Родителя нет в этой заявке (устаревшая страница, ошибочный id) — отказ, а не ответ в корень (#5853).
    /// </summary>
    [Fact]
    public async Task AddComment_WithMissingParentComment_Throws_AndDoesNotSave()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);

        _ = await Should.ThrowAsync<ParentCommentNotFoundException>(
            () => CreateService().AddComment(
                claim.GetId(), parentCommentId: 12345, isVisibleToPlayer: true, "отвечаю"));

        claim.CommentDiscussion.Comments.ShouldBeEmpty();
        SaveChangesCallCount.ShouldBe(0);
        SentNotifications.ShouldBeEmpty();
    }

    [Fact]
    public async Task ModerateFinanceOperation_WithoutParentComment_Throws_AndDoesNotSave()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);

        _ = await Should.ThrowAsync<ParentCommentNotFoundException>(
            () => CreateService().ModerateFinanceOperation(
                new FinanceOperationIdentification(claim.GetId(), 12345), "принято", FinanceOperationAction.Approve));

        claim.CommentDiscussion.Comments.ShouldBeEmpty();
        SaveChangesCallCount.ShouldBe(0);
        SentNotifications.ShouldBeEmpty();
    }

    /// <summary>
    /// Ответить на скрытый от игрока комментарий так, чтобы игрок ответ увидел, нельзя.
    /// </summary>
    [Fact]
    public async Task AddComment_VisibleReplyToHiddenComment_Throws_AndDoesNotSave()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        var hidden = mock.CreateComment(claim, "только для мастеров", isVisibleToPlayer: false);

        _ = await Should.ThrowAsync<EntityWrongStatusException>(
            () => CreateService().AddComment(
                claim.GetId(), hidden.CommentId, isVisibleToPlayer: true, "отвечаю"));

        SaveChangesCallCount.ShouldBe(0);
        SentNotifications.ShouldBeEmpty();
    }

    [Fact]
    public async Task AddComment_SecretReplyToHiddenComment_Works()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        var hidden = mock.CreateComment(claim, "только для мастеров", isVisibleToPlayer: false);

        await CreateService().AddComment(
            claim.GetId(), hidden.CommentId, isVisibleToPlayer: false, "отвечаю");

        claim.CommentDiscussion.Comments.Last().Parent.ShouldBe(hidden);
        SaveChangesCallCount.ShouldBe(1);
        SentNotifications.Count.ShouldBe(1);
    }

    /// <summary>
    /// Комментарий с неодобренной финансовой операцией — то, что модерирует мастер.
    /// </summary>
    private Comment CreateCommentWithProposedPayment(Claim claim, int money = 100, PaymentType? paymentType = null)
    {
        var comment = mock.CreateComment(claim, "внёс взнос");
        var finance = new FinanceOperation
        {
            Claim = claim,
            Comment = comment,
            CommentId = comment.CommentId,
            ProjectId = mock.Project.ProjectId,
            // Только скалярный id: владельца способа оплаты сервис берёт из метаданных проекта, а не из навигации
            PaymentTypeId = paymentType?.PaymentTypeId,
            MoneyAmount = money,
            State = FinanceOperationState.Proposed,
            OperationType = FinanceOperationType.Submit,
            OperationDate = DateTime.UtcNow,
        };
        comment.Finance = finance;
        claim.FinanceOperations.Add(finance);
        return comment;
    }

    /// <summary>
    /// Автора и владельца способа оплаты сервис берёт по id (#6792). Навигация на автора здесь пуста, как
    /// у незагруженной сущности; владелец способа оплаты — не автор, чтобы их нельзя было перепутать.
    /// </summary>
    [Fact]
    public async Task AddComment_ReplyToFinanceComment_NotifiesAuthorAndPaymentOwner()
    {
        var cashier = mock.CreateMaster("Кассир");
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        var parent = CreateCommentWithProposedPayment(claim, paymentType: mock.CreateCashPaymentType(cashier));
        parent.Author = null!;
        mock.ReInitProjectInfo();

        await CreateService(mock.Player.UserId).AddComment(
            claim.GetId(), parent.CommentId, isVisibleToPlayer: true, "отвечаю");

        var notification = SentNotifications.ShouldHaveSingleItem().ShouldBeOfType<ClaimSimpleChangedNotification>();
        notification.ParentCommentAuthor.ShouldNotBeNull().UserId.ShouldBe(new UserIdentification(mock.Master.UserId));
        notification.PaymentOwner.ShouldNotBeNull().UserId.ShouldBe(new UserIdentification(cashier.UserId));
    }

    [Fact]
    public async Task AddComment_ReplyToOrdinaryComment_HasNoPaymentOwner()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        CreateCommentWithProposedPayment(claim, paymentType: mock.CreateCashPaymentType(mock.Master));
        var parent = mock.CreateComment(claim, "просто вопрос");
        mock.ReInitProjectInfo();

        await CreateService(mock.Player.UserId).AddComment(
            claim.GetId(), parent.CommentId, isVisibleToPlayer: true, "отвечаю");

        SentNotifications.ShouldHaveSingleItem()
            .ShouldBeOfType<ClaimSimpleChangedNotification>()
            .PaymentOwner.ShouldBeNull();
    }

    /// <summary>
    /// Финансовая операция заведена в комментарии с тем же id.
    /// </summary>
    private static FinanceOperationIdentification OperationId(Claim claim, Comment comment)
        => new(claim.GetId(), comment.CommentId);

    [Fact]
    public async Task ModerateFinanceOperation_Approving_ApprovesOperation_AndMarksComment()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        var parent = CreateCommentWithProposedPayment(claim);

        await CreateService().ModerateFinanceOperation(
            OperationId(claim, parent), "ок", FinanceOperationAction.Approve);

        parent.Finance.State.ShouldBe(FinanceOperationState.Approved);
        var comment = claim.CommentDiscussion.Comments.Last();
        comment.ExtraAction.ShouldBe(CommentExtraAction.ApproveFinance);

        // Решение по деньгам игрок обязан увидеть, поэтому видимость — не выбор мастера.
        comment.IsVisibleToPlayer.ShouldBeTrue();

        // И при этом модерация денег не двигает саму заявку: по существу заявки мастер не ответил.
        claim.ClaimStatus.ShouldBe(ClaimStatus.AddedByUser);

        SaveChangesCallCount.ShouldBe(1);
        SentNotifications.Count.ShouldBe(1);
    }

    [Fact]
    public async Task ModerateFinanceOperation_Declining_DeclinesOperation()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        var parent = CreateCommentWithProposedPayment(claim);

        await CreateService().ModerateFinanceOperation(
            OperationId(claim, parent), "нет", FinanceOperationAction.Decline);

        parent.Finance.State.ShouldBe(FinanceOperationState.Declined);
        claim.CommentDiscussion.Comments.Last().ExtraAction.ShouldBe(CommentExtraAction.RejectFinance);
        SaveChangesCallCount.ShouldBe(1);
    }

    /// <summary>
    /// Мастер без права на деньги подтверждает поступления на свой способ оплаты, но не на чужой.
    /// </summary>
    [Fact]
    public async Task ModerateFinanceOperation_PaymentTypeOwnerWithoutMoneyPermission_ApprovesOwnPaymentType()
    {
        var cashier = CreateMasterWithoutMoneyPermission();
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        var parent = CreateCommentWithProposedPayment(claim, paymentType: mock.CreateCashPaymentType(cashier));

        await CreateService(cashier.UserId).ModerateFinanceOperation(
            OperationId(claim, parent), "получил", FinanceOperationAction.Approve);

        parent.Finance.State.ShouldBe(FinanceOperationState.Approved);
        SaveChangesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task ModerateFinanceOperation_MasterWithoutMoneyPermission_OtherPaymentType_Throws_AndDoesNotSave()
    {
        var cashier = CreateMasterWithoutMoneyPermission();
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        var parent = CreateCommentWithProposedPayment(claim, paymentType: mock.CreateCashPaymentType(mock.Master));

        _ = await Should.ThrowAsync<NoAccessToProjectException>(
            () => CreateService(cashier.UserId).ModerateFinanceOperation(
                OperationId(claim, parent), "получил", FinanceOperationAction.Approve));

        parent.Finance.State.ShouldBe(FinanceOperationState.Proposed);
        SaveChangesCallCount.ShouldBe(0);
    }

    private User CreateMasterWithoutMoneyPermission()
    {
        var master = mock.CreateMaster("Кассир");
        mock.Project.ProjectAcls.Single(acl => acl.UserId == master.UserId).CanManageMoney = false;
        mock.ReInitProjectInfo();
        return master;
    }

    [Fact]
    public async Task ModerateFinanceOperation_AlreadyModerated_Throws_AndDoesNotSave()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        var parent = CreateCommentWithProposedPayment(claim);
        parent.Finance.State = FinanceOperationState.Approved;

        _ = await Should.ThrowAsync<ValueAlreadySetException>(
            () => CreateService().ModerateFinanceOperation(
                OperationId(claim, parent), "ещё раз", FinanceOperationAction.Approve));

        SaveChangesCallCount.ShouldBe(0);
        SentNotifications.ShouldBeEmpty();
    }

    #endregion

    #region MoveByMaster

    [Fact]
    public async Task MoveByMaster_MovesApprovedClaim_AndMovesApprovedClaimMark()
    {
        var oldCharacter = mock.CreateCharacter("Вася");
        var claim = mock.CreateApprovedClaim(oldCharacter, mock.Player);
        var target = mock.CreateCharacter("Петя");
        mock.ReInitProjectInfo();

        await CreateService().MoveByMaster(claim.GetId(), "переносим", target.GetId());

        claim.Character.ShouldBe(target);
        oldCharacter.ApprovedClaim.ShouldBeNull();
        target.ApprovedClaim.ShouldBe(claim);

        SaveChangesCallCount.ShouldBe(1);
        var notification = SentNotifications.ShouldHaveSingleItem().ShouldBeOfType<ClaimSimpleChangedNotification>();
        notification.CommentExtraAction.ShouldBe(CommentExtraAction.MoveByMaster);
        notification.AnotherCharacterId.ShouldBe(oldCharacter.GetId());
    }

    [Fact]
    public async Task MoveByMaster_MovesPendingClaim_WithoutTouchingApprovedClaim()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        var oldCharacter = claim.Character;
        var target = mock.CreateCharacter("Петя");
        mock.ReInitProjectInfo();

        await CreateService().MoveByMaster(claim.GetId(), "переносим", target.GetId());

        claim.Character.ShouldBe(target);
        target.ApprovedClaim.ShouldBeNull();
        oldCharacter.ApprovedClaim.ShouldBeNull();
        SaveChangesCallCount.ShouldBe(1);
        SentNotifications.Count.ShouldBe(1);
    }

    /// <summary>
    /// Персонаж уже занят другой утверждённой заявкой — переносить туда нельзя, и мастер это
    /// обойти не может.
    /// </summary>
    [Fact]
    public async Task MoveByMaster_ToBusyCharacter_Throws_AndDoesNotSave()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        var target = mock.CreateCharacter("Петя");
        _ = mock.CreateApprovedClaim(target, mock.Master);
        mock.ReInitProjectInfo();

        _ = await Should.ThrowAsync<ClaimTargetIsNotAcceptingClaims>(
            () => CreateService().MoveByMaster(claim.GetId(), "переносим", target.GetId()));

        claim.Character.ShouldNotBe(target);
        SaveChangesCallCount.ShouldBe(0);
        SentNotifications.ShouldBeEmpty();
    }

    [Fact]
    public async Task MoveByMaster_ByPlayer_Throws_AndDoesNotSave()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        var target = mock.CreateCharacter("Петя");
        mock.ReInitProjectInfo();

        _ = await Should.ThrowAsync<NoAccessToProjectException>(
            () => CreateService(mock.Player.UserId).MoveByMaster(claim.GetId(), "переносим", target.GetId()));

        claim.Character.ShouldNotBe(target);
        SaveChangesCallCount.ShouldBe(0);
        SentNotifications.ShouldBeEmpty();
    }

    #endregion

    #region CheckInClaim

    private Claim CreateApprovedClaimForCheckIn()
    {
        var character = mock.CreateCharacter("Вася");
        var claim = mock.CreateApprovedClaim(character, mock.Player);
        mock.ReInitProjectInfo();
        return claim;
    }

    [Fact]
    public async Task CheckInClaim_WithoutMoney_ChecksIn_SavesOnce_AndNotifiesOnce()
    {
        var claim = CreateApprovedClaimForCheckIn();

        await CreateService().CheckInClaim(claim.GetId());

        claim.ClaimStatus.ShouldBe(ClaimStatus.CheckedIn);
        claim.CheckInDate.ShouldNotBeNull();
        claim.Character.InGame.ShouldBeTrue();

        SaveChangesCallCount.ShouldBe(1);
        SentNotifications.ShouldHaveSingleItem()
            .ShouldBeOfType<ClaimSimpleChangedNotification>()
            .CommentExtraAction.ShouldBe(CommentExtraAction.CheckedIn);
    }

    /// <summary>
    /// Взнос на стойке принимается отдельной операцией до регистрации (#4890), сама регистрация
    /// с долгом не проходит.
    /// </summary>
    [Fact]
    public async Task CheckInClaim_WithFeeDue_Throws_AndDoesNotSave()
    {
        var claim = CreateApprovedClaimForCheckIn();
        claim.CurrentFee = 100;

        _ = await Should.ThrowAsync<ClaimWrongStatusException>(
            () => CreateService().CheckInClaim(claim.GetId()));

        claim.ClaimStatus.ShouldBe(ClaimStatus.Approved);
        SaveChangesCallCount.ShouldBe(0);
        SentNotifications.ShouldBeEmpty();
    }

    [Fact]
    public async Task CheckInClaim_OfNotApprovedClaim_Throws_AndDoesNotSave()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);

        _ = await Should.ThrowAsync<ClaimWrongStatusException>(
            () => CreateService().CheckInClaim(claim.GetId()));

        claim.ClaimStatus.ShouldBe(ClaimStatus.AddedByUser);
        SaveChangesCallCount.ShouldBe(0);
        SentNotifications.ShouldBeEmpty();
    }

    [Fact]
    public async Task CheckInClaim_ByPlayer_Throws_AndDoesNotSave()
    {
        var claim = CreateApprovedClaimForCheckIn();

        _ = await Should.ThrowAsync<NoAccessToProjectException>(
            () => CreateService(mock.Player.UserId).CheckInClaim(claim.GetId()));

        claim.ClaimStatus.ShouldBe(ClaimStatus.Approved);
        SaveChangesCallCount.ShouldBe(0);
        SentNotifications.ShouldBeEmpty();
    }

    #endregion

    #region Отзыв приглашений на совместное проживание

    /// <summary>
    /// Приглашения отклоняются в том же единственном сохранении, что и сама заявка. До миграции их
    /// отзыв шёл на собственном <c>DbContext</c> со своим <c>SaveChanges</c> — то есть коммитился
    /// независимо от внешней операции (ADR014).
    /// </summary>
    [Fact]
    public async Task DeclineByMaster_WithInvites_DeclinesThemInSameSave_AndMailsAfterNotification()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        var neighbourClaim = CreateClaim(ClaimStatus.AddedByUser, "Сосед");
        var invite = mock.CreateAccommodationInvite(claim, neighbourClaim);

        var invitesDeclinedAtSave = false;
        OnSaveChanges = _ => invitesDeclinedAtSave = invite.IsAccepted == InviteState.Declined;

        await CreateService().DeclineByMaster(
            claim.GetId(), ClaimDenialReason.Refused, "отказ", deleteCharacter: false);

        invite.IsAccepted.ShouldBe(InviteState.Declined);
        invite.ResolveDescription.ShouldBe(ResolveDescription.ClaimCanceled);

        // Главное: отзыв приглашений попал в то же сохранение, а не в своё собственное.
        invitesDeclinedAtSave.ShouldBeTrue();
        SaveChangesCallCount.ShouldBe(1);

        // Уведомление о снятии приглашения уходит после уведомления по комментарию.
        var notification = SentInviteNotifications.ShouldHaveSingleItem();
        notification.Kind.ShouldBe(InviteChangeKind.Cancelled);
        notification.RecipientClaims.ShouldBe([neighbourClaim.GetId()]);
        notification.Host.ShouldBe(claim.GetId());
        notification.Initiator.UserId.ShouldBe(mock.Master.GetId());

        SentInOrder.Count.ShouldBe(2);
        _ = SentInOrder[0].ShouldBeOfType<ClaimSimpleChangedNotification>();
        _ = SentInOrder[1].ShouldBeOfType<AccommodationInviteNotification>();
    }

    [Fact]
    public async Task DeclineByPlayer_WithInvites_DeclinesThem()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        var neighbourClaim = CreateClaim(ClaimStatus.AddedByUser, "Сосед");

        // Приглашение, полученное отклоняемой заявкой, снимается так же, как и отправленное ею.
        var invite = mock.CreateAccommodationInvite(neighbourClaim, claim);

        await CreateService(mock.Player.UserId).DeclineByPlayer(claim.GetId(), "передумал");

        invite.IsAccepted.ShouldBe(InviteState.Declined);
        SaveChangesCallCount.ShouldBe(1);
        SentInviteNotifications.ShouldHaveSingleItem()
            .RecipientClaims.ShouldBe([neighbourClaim.GetId()]);
    }

    /// <summary>Приглашений нет — уведомлений тоже нет, и лишних запросов не понадобилось.</summary>
    [Fact]
    public async Task DeclineByMaster_WithoutInvites_SendsNoInviteNotification()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);

        await CreateService().DeclineByMaster(
            claim.GetId(), ClaimDenialReason.Refused, "отказ", deleteCharacter: false);

        SentInviteNotifications.ShouldBeEmpty();
        SentRoomNotifications.ShouldBeEmpty();
    }

    /// <summary>
    /// Отвеченные приглашения — история: отклонение заявки не переписывает их в «отклонено из-за
    /// отмены заявки» и не шлёт второй стороне уведомление по давно решённому приглашению (#5452).
    /// </summary>
    [Fact]
    public async Task DeclineByMaster_WithAnsweredInvites_KeepsThemAndSendsNoNotification()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        var acceptedNeighbour = CreateClaim(ClaimStatus.AddedByUser, "Принявший");
        var declinedNeighbour = CreateClaim(ClaimStatus.AddedByUser, "Отказавший");

        var accepted = mock.CreateAccommodationInvite(claim, acceptedNeighbour);
        accepted.IsAccepted = InviteState.Accepted;
        accepted.ResolveDescription = ResolveDescription.Accepted;

        var declined = mock.CreateAccommodationInvite(declinedNeighbour, claim);
        declined.IsAccepted = InviteState.Declined;
        declined.ResolveDescription = ResolveDescription.Declined;

        await CreateService().DeclineByMaster(
            claim.GetId(), ClaimDenialReason.Refused, "отказ", deleteCharacter: false);

        accepted.IsAccepted.ShouldBe(InviteState.Accepted);
        accepted.ResolveDescription.ShouldBe(ResolveDescription.Accepted);
        declined.IsAccepted.ShouldBe(InviteState.Declined);
        declined.ResolveDescription.ShouldBe(ResolveDescription.Declined);
        SentInviteNotifications.ShouldBeEmpty();
    }

    #endregion

    #region SetAccommodationType

    [Fact]
    public async Task SetAccommodationType_ToNewType_CreatesRequest_SavesOnce()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        var newType = mock.CreateAccommodationType("Домик");

        await CreateService().SetAccommodationType(
            ProjectId.Value, claim.ClaimId, newType.Id);

        var request = mock.GetAccommodationGroup(claim);
        request.AccommodationTypeId.ShouldBe(newType.Id);
        request.IsAccepted.ShouldBe(InviteState.Accepted);
        MembersOf(request).ShouldBe([claim]);

        SaveChangesCallCount.ShouldBe(1);
        SentInviteNotifications.ShouldBeEmpty();
        SentRoomNotifications.ShouldBeEmpty();
    }

    /// <summary>
    /// Выбор гостевого типа устраивает одиночную группу без комнаты: расселение не требуется,
    /// комната не назначается (#1945).
    /// </summary>
    [Fact]
    public async Task SetAccommodationType_ToGuestType_CreatesRequestWithoutRoom()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        var guestType = mock.CreateAccommodationType("Гостевое поселение", isInfinite: true);

        await CreateService().SetAccommodationType(
            ProjectId.Value, claim.ClaimId, guestType.Id);

        var request = mock.GetAccommodationGroup(claim);
        request.AccommodationTypeId.ShouldBe(guestType.Id);
        request.AccommodationId.ShouldBeNull();
        MembersOf(request).ShouldBe([claim]);
        SentRoomNotifications.ShouldBeEmpty();
    }

    /// <summary>
    /// Смена типа у уже поселённой заявки: старая комната покидается, письмо о выезде уходит
    /// уведомлением — то есть после сохранения.
    /// </summary>
    [Fact]
    public async Task SetAccommodationType_WhenAlreadyInRoom_LeavesOldRoom_AndNotifiesAfterSave()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        var oldRequest = CreateAccommodation(claim);
        var newType = mock.CreateAccommodationType("Домик");

        var savesWhenNotificationSent = -1;
        accommodationNotifications.OnNotification = () => savesWhenNotificationSent = SaveChangesCallCount;

        await CreateService().SetAccommodationType(
            ProjectId.Value, claim.ClaimId, newType.Id);

        var request = mock.GetAccommodationGroup(claim);
        request.ShouldNotBe(oldRequest);
        request.AccommodationTypeId.ShouldBe(newType.Id);
        // Заявка жила в группе одна — опустевшая группа удалена.
        mock.AccommodationRequests.ShouldNotContain(oldRequest);

        SaveChangesCallCount.ShouldBe(1);
        var notification = SentRoomNotifications.ShouldHaveSingleItem();
        notification.Kind.ShouldBe(RoomOccupancyChangeKind.LeftRoom);
        notification.RoomCategoryId.ShouldBe(new RoomCategoryIdentification(ProjectId, mock.Rooms.ShouldHaveSingleItem().RoomCategoryId));
        notification.Remaining.ShouldBeEmpty();
        savesWhenNotificationSent.ShouldBe(1);
    }

    /// <summary>Тип уже такой — ранний выход обязан остаться холостым.</summary>
    [Fact]
    public async Task SetAccommodationType_ToSameType_DoesNothing()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        var request = CreateAccommodation(claim);

        await CreateService().SetAccommodationType(
            ProjectId.Value, claim.ClaimId, request.AccommodationTypeId);

        claim.AccommodationRequest_Id.ShouldBe(request.Id);
        mock.AccommodationRequests.ShouldBe([request]);
        SaveChangesCallCount.ShouldBe(0);
        SentNotifications.ShouldBeEmpty();
        SentInviteNotifications.ShouldBeEmpty();
        SentRoomNotifications.ShouldBeEmpty();
    }

    [Fact]
    public async Task SetAccommodationType_ToUnknownType_Throws_AndDoesNotSave()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);

        _ = await Should.ThrowAsync<AccommodationTypeNotFoundException>(
            () => CreateService().SetAccommodationType(ProjectId.Value, claim.ClaimId, 12345));

        SaveChangesCallCount.ShouldBe(0);
        SentInviteNotifications.ShouldBeEmpty();
        SentRoomNotifications.ShouldBeEmpty();
    }

    /// <summary>
    /// <see cref="ClaimAccessRequirement.AccommodationChange"/> в действии: у неутверждённой заявки
    /// менять поселение может только обладатель <c>CanSetPlayersAccommodations</c>, у утверждённой —
    /// ещё и сам игрок.
    /// </summary>
    [Fact]
    public async Task SetAccommodationType_OfNotApprovedClaim_ByPlayer_Throws_AndDoesNotSave()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        var newType = mock.CreateAccommodationType("Домик");

        _ = await Should.ThrowAsync<NoAccessToProjectException>(
            () => CreateService(mock.Player.UserId).SetAccommodationType(
                ProjectId.Value, claim.ClaimId, newType.Id));

        claim.AccommodationRequest_Id.ShouldBeNull();
        SaveChangesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task SetAccommodationType_OfApprovedClaim_ByPlayer_Works()
    {
        var character = mock.CreateCharacter("Вася");
        var claim = mock.CreateApprovedClaim(character, mock.Player);
        mock.ReInitProjectInfo();
        var newType = mock.CreateAccommodationType("Домик");

        await CreateService(mock.Player.UserId).SetAccommodationType(
            ProjectId.Value, claim.ClaimId, newType.Id);

        mock.GetAccommodationGroup(claim).AccommodationTypeId.ShouldBe(newType.Id);
        SaveChangesCallCount.ShouldBe(1);
    }

    #endregion

    #region LeaveAccommodationGroupAsync

    [Fact]
    public async Task LeaveAccommodationGroup_WithoutAccommodation_DoesNothing()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);

        await CreateService().LeaveAccommodationGroupAsync(ProjectId.Value, claim.ClaimId);

        claim.AccommodationRequest_Id.ShouldBeNull();
        mock.AccommodationRequests.ShouldBeEmpty();
        SaveChangesCallCount.ShouldBe(0);
        SentInviteNotifications.ShouldBeEmpty();
        SentRoomNotifications.ShouldBeEmpty();
        SentNotifications.ShouldBeEmpty();
    }

    /// <summary>
    /// Заявка живёт в номере одна — выходить не из чего, и это тоже холостой ранний выход.
    /// </summary>
    [Fact]
    public async Task LeaveAccommodationGroup_WhenSoleDweller_DoesNothing()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        var request = CreateAccommodation(claim);

        await CreateService().LeaveAccommodationGroupAsync(ProjectId.Value, claim.ClaimId);

        claim.AccommodationRequest_Id.ShouldBe(request.Id);
        mock.AccommodationRequests.ShouldBe([request]);
        MembersOf(request).ShouldBe([claim]);
        SaveChangesCallCount.ShouldBe(0);
        SentInviteNotifications.ShouldBeEmpty();
        SentRoomNotifications.ShouldBeEmpty();
    }

    [Fact]
    public async Task LeaveAccommodationGroup_FromSharedRoom_MovesToOwnRequest()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        var neighbourClaim = CreateClaim(ClaimStatus.AddedByUser, "Сосед");
        var accommodationType = mock.CreateAccommodationType();
        var request = mock.CreateAccommodationRequest(accommodationType, claim, neighbourClaim);
        var room = mock.CreateRoom(request, "Шатёр");

        await CreateService().LeaveAccommodationGroupAsync(ProjectId.Value, claim.ClaimId);

        // Старая группа не опустела — остаётся с соседом.
        mock.AccommodationRequests.ShouldContain(request);
        MembersOf(request).ShouldBe([neighbourClaim]);
        neighbourClaim.AccommodationRequest_Id.ShouldBe(request.Id);

        // Ушедший получил собственную одноместную заявку того же типа.
        var ownRequest = mock.GetAccommodationGroup(claim);
        ownRequest.ShouldNotBe(request);
        ownRequest.AccommodationTypeId.ShouldBe(accommodationType.Id);
        ownRequest.IsAccepted.ShouldBe(InviteState.Accepted);
        ownRequest.AccommodationId.ShouldBeNull();
        MembersOf(ownRequest).ShouldBe([claim]);

        SaveChangesCallCount.ShouldBe(1);
        var notification = SentRoomNotifications.ShouldHaveSingleItem();
        notification.Kind.ShouldBe(RoomOccupancyChangeKind.LeftRoom);
        notification.RoomId.ShouldBe(new AccommodationRoomIdentification(ProjectId, room.Id));
        notification.RoomName.ShouldBe("Шатёр");
        notification.RoomCategoryId.ShouldBe(new RoomCategoryIdentification(ProjectId, room.RoomCategoryId));
        notification.Changed.ShouldBe([claim.GetId()]);
        notification.Remaining.ShouldBe([neighbourClaim.GetId()]);
    }

    /// <summary>
    /// Выход из нерасселённой группы двоих: комнаты нет — нет и уведомления о выезде, а состав
    /// старой группы меняется ключом заявки, без удаления группы.
    /// </summary>
    [Fact]
    public async Task LeaveAccommodationGroup_FromUnplacedGroupOfTwo_MovesToOwnRequest_WithoutNotification()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        var neighbourClaim = CreateClaim(ClaimStatus.AddedByUser, "Сосед");
        var accommodationType = mock.CreateAccommodationType();
        var request = mock.CreateAccommodationRequest(accommodationType, claim, neighbourClaim);

        await CreateService().LeaveAccommodationGroupAsync(ProjectId.Value, claim.ClaimId);

        mock.AccommodationRequests.Count.ShouldBe(2);
        MembersOf(request).ShouldBe([neighbourClaim]);

        var ownRequest = mock.GetAccommodationGroup(claim);
        ownRequest.ShouldNotBe(request);
        ownRequest.AccommodationTypeId.ShouldBe(accommodationType.Id);

        SaveChangesCallCount.ShouldBe(1);
        SentRoomNotifications.ShouldBeEmpty();
    }

    [Fact]
    public async Task LeaveAccommodationGroup_OfNotApprovedClaim_ByPlayer_Throws_AndDoesNotSave()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        _ = CreateAccommodation(claim);

        _ = await Should.ThrowAsync<NoAccessToProjectException>(
            () => CreateService(mock.Player.UserId)
                .LeaveAccommodationGroupAsync(ProjectId.Value, claim.ClaimId));

        SaveChangesCallCount.ShouldBe(0);
    }

    #endregion

    #region ReadOnly-поля (ADR037 §2)

    private ProjectFieldInfo AddRestrictedField(
        ProjectFieldType type = ProjectFieldType.String,
        ProjectFieldEditAccess editAccess = ProjectFieldEditAccess.ReadOnly) => mock.AddField(f =>
    {
        f.FieldType = type;
        f.FieldName = "Не меняется";
        f.CanPlayerView = true;
        f.EditAccess = editAccess;
    });

    private string? SavedValue(Character character, ProjectFieldInfo field)
        => FieldLayerContainer.DeserializeFieldLayer(mock.ProjectInfo, character.JsonData).GetValue(field);

    /// <summary>
    /// Игрок заполнил поле до запрета. Значение персонажа (у нового из шаблона — значение шаблона) важнее.
    /// </summary>
    [Theory]
    [InlineData(false, "персонажа", "персонажа")]
    [InlineData(false, null, "игрока")]
    [InlineData(true, "шаблона", "шаблона")]
    [InlineData(true, null, "игрока")]
    public async Task ApproveByMaster_ReadOnlyField_CharacterValueWins(bool toSlot, string? characterValue, string expected)
    {
        var field = AddRestrictedField();
        var claim = CreateClaim(ClaimStatus.AddedByUser, toSlot: toSlot);
        MockedProject.AssignFieldValues(claim.Character, new FieldWithValue(field, characterValue));
        MockedProject.AssignFieldValues(claim, new FieldWithValue(field, "игрока"));

        await CreateService().ApproveByMaster(claim.GetId(), "принято");

        SavedValue(claim.Character, field).ShouldBe(expected);
    }

    /// <summary>У остальных полей правило прежнее: значение из заявки заменяет значение персонажа.</summary>
    [Fact]
    public async Task ApproveByMaster_OrdinaryField_ClaimValueWins()
    {
        var field = AddRestrictedField(editAccess: ProjectFieldEditAccess.Player);
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        MockedProject.AssignFieldValues(claim.Character, new FieldWithValue(field, "персонажа"));
        MockedProject.AssignFieldValues(claim, new FieldWithValue(field, "игрока"));

        await CreateService().ApproveByMaster(claim.GetId(), "принято");

        SavedValue(claim.Character, field).ShouldBe("игрока");
    }

    /// <summary>Перенос заявки значений не меняет, а при принятии важнее значение нового персонажа.</summary>
    [Fact]
    public async Task MoveByMaster_ThenApprove_ReadOnlyFieldOfNewCharacterWins()
    {
        var field = AddRestrictedField();
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        MockedProject.AssignFieldValues(claim, new FieldWithValue(field, "игрока"));
        var target = mock.CreateCharacter("Петя");
        MockedProject.AssignFieldValues(target, new FieldWithValue(field, "Пети"));
        mock.ReInitProjectInfo();

        await CreateService().MoveByMaster(claim.GetId(), "перенос", target.GetId());

        FieldLayerContainer.DeserializeFieldLayer(mock.ProjectInfo, claim.JsonData).GetValue(field).ShouldBe("игрока");
        SavedValue(target, field).ShouldBe("Пети");
        // В бою обратную навигацию чинит EF
        target.Claims.Add(claim);

        await CreateService().ApproveByMaster(claim.GetId(), "принято");

        SavedValue(target, field).ShouldBe("Пети");
    }

    /// <summary>
    /// Игрок прислал несуществующего пользователя в закрытое поле: отказ обычный, без названия поля, и ничего не записано.
    /// </summary>
    [Fact]
    public async Task AddClaimFromUser_ReadOnlyField_IsRefusedWithoutFieldName()
    {
        var field = AddRestrictedField(ProjectFieldType.UserLink);
        var (character, _) = CreateTarget();
        var fields = new FieldLayerContainer(mock.ProjectInfo, new Dictionary<int, string?> { [field.Id.ProjectFieldId] = "100500" });

        var exception = await Should.ThrowAsync<NoAccessToProjectException>(
            () => CreateService(mock.Player.UserId)
                .AddClaimFromUser(character.GetId(), "хочу играть", fields, sensitiveDataAllowed: false));

        exception.Message.ShouldNotContain(field.Name);
        SaveChangesCallCount.ShouldBe(0);
        mock.ProjectInfo.GetFieldById(field.Id).WasEverUsed.ShouldBeFalse();
    }

    [Fact]
    public async Task AddClaimFromMaster_ReadOnlyField_IsRefusedWithoutPartialSave()
    {
        var field = AddRestrictedField();
        var (character, _) = CreateTarget();
        var fields = new FieldLayerContainer(mock.ProjectInfo, new Dictionary<int, string?> { [field.Id.ProjectFieldId] = "значение" });

        await Should.ThrowAsync<FieldReadOnlyException>(
            () => CreateService().AddClaimFromMaster(character.GetId(), mock.Player.GetId(), "приглашаю", fields));

        SaveChangesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task SaveFieldsFromClaim_ReadOnlyField_IsRefusedWithoutPartialSave()
    {
        var field = AddRestrictedField();
        var claim = CreateClaim(ClaimStatus.AddedByUser);
        var fields = new FieldLayerContainer(mock.ProjectInfo, new Dictionary<int, string?> { [field.Id.ProjectFieldId] = "значение" });

        await Should.ThrowAsync<FieldReadOnlyException>(() => CreateService().SaveFieldsFromClaim(claim.GetId(), fields));
        await Should.ThrowAsync<NoAccessToProjectException>(
            () => CreateService(mock.Player.UserId).SaveFieldsFromClaim(claim.GetId(), fields));

        SaveChangesCallCount.ShouldBe(0);
    }

    #endregion

    #region SaveFieldsFromClaim

    [Fact]
    public async Task SaveFieldsFromClaim_SavesOnce_AndSendsNothing()
    {
        var claim = CreateClaim(ClaimStatus.AddedByUser);

        await CreateService().SaveFieldsFromClaim(
            claim.GetId(), FieldLayerContainer.Empty(mock.ProjectInfo));

        SaveChangesCallCount.ShouldBe(1);

        // Отправка письма об изменении полей была закомментирована и до миграции — см. ADR014.
        SentNotifications.ShouldBeEmpty();
        SentInviteNotifications.ShouldBeEmpty();
        SentRoomNotifications.ShouldBeEmpty();
    }

    [Fact]
    public async Task SaveFieldsFromClaim_ByStranger_Throws_AndDoesNotSave()
    {
        var claim = CreateClaimOfAnotherPlayer();

        _ = await Should.ThrowAsync<NoAccessToProjectException>(
            () => CreateService(mock.Player.UserId).SaveFieldsFromClaim(
                claim.GetId(), FieldLayerContainer.Empty(mock.ProjectInfo)));

        SaveChangesCallCount.ShouldBe(0);
    }

    /// <summary>
    /// Первое заполнение поля отмечает его использованным (его уже нельзя удалить окончательно) —
    /// даже если заполняет игрок, у которого нет прав на настройку полей.
    /// </summary>
    [Fact]
    public async Task SaveFieldsFromClaim_FirstFillByPlayer_MarksFieldUsed()
    {
        var fieldInfo = mock.AddField(f =>
        {
            f.FieldType = ProjectFieldType.String;
            f.FieldBoundTo = FieldBoundTo.Claim;
            f.CanPlayerView = true;
            f.EditAccess = ProjectFieldEditAccess.Player;
        });
        var claim = CreateClaim(ClaimStatus.AddedByUser);

        await CreateService(mock.Player.UserId).SaveFieldsFromClaim(
            claim.GetId(),
            new FieldLayerContainer(mock.ProjectInfo, new Dictionary<int, string?> { [fieldInfo.Id.ProjectFieldId] = "значение" }));

        mock.Project.ProjectFields.Single(f => f.ProjectFieldId == fieldInfo.Id.ProjectFieldId).WasEverUsed.ShouldBeTrue();
        // Отдельное сохранение отметки, затем сохранение самих полей.
        SaveChangesCallCount.ShouldBe(2);
    }

    #endregion

    #region MoveToSecondRole

    /// <summary>
    /// Зарегистрированная заявка и свободный персонаж, на которого игрок выходит второй ролью.
    /// </summary>
    private (Claim OldClaim, Character Target) CreateSecondRoleSetup()
    {
        var oldCharacter = mock.CreateCharacter("Вася");
        var oldClaim = mock.CreateCheckedInClaim(oldCharacter, mock.Player);
        oldCharacter.InGame = true;
        var target = mock.CreateCharacter("Петя");
        mock.ReInitProjectInfo();
        return (oldClaim, target);
    }

    /// <summary>Заявка, созданная операцией: это единственная заявка, которой не было до неё.</summary>
    private Claim NewClaimBesides(Claim oldClaim)
        => mock.Project.Claims.Single(claim => claim != oldClaim);

    [Fact]
    public async Task MoveToSecondRole_TakesPlayerOutOfGame_AndCreatesApprovedClaimOnTarget()
    {
        var (oldClaim, target) = CreateSecondRoleSetup();

        _ = await CreateService().MoveToSecondRole(oldClaim.GetId(), target.GetId(), "вторая роль");

        oldClaim.ClaimStatus.ShouldBe(ClaimStatus.Approved);
        oldClaim.Character.InGame.ShouldBeFalse();

        var newClaim = NewClaimBesides(oldClaim);
        newClaim.ClaimStatus.ShouldBe(ClaimStatus.Approved);
        newClaim.Character.ShouldBe(target);
        newClaim.PlayerUserId.ShouldBe(mock.Player.UserId);
        newClaim.CurrentFee.ShouldBe(0);
        newClaim.MasterAcceptedDate.ShouldNotBeNull();
        target.ApprovedClaim.ShouldBe(newClaim);

        newClaim.CommentDiscussion.Comments.ShouldHaveSingleItem()
            .ExtraAction.ShouldBe(CommentExtraAction.SecondRole);
        oldClaim.CommentDiscussion.Comments.ShouldHaveSingleItem()
            .ExtraAction.ShouldBe(CommentExtraAction.OutOfGame);

        // Путь создания заявки двухфазный: комментарий появляется между сохранениями (ADR014).
        SaveChangesCallCount.ShouldBe(2);
    }

    /// <summary>
    /// Утверждённая заявка не может лежать на шаблоне: из шаблона создаётся персонаж при принятии,
    /// а вторая роль выдаётся сразу утверждённой, мимо этого шага. Правило то же, что при переносе
    /// утверждённой заявки в шаблон.
    /// </summary>
    [Fact]
    public async Task MoveToSecondRole_ToSlot_Throws_AndDoesNotSave()
    {
        var (oldClaim, _) = CreateSecondRoleSetup();
        var slot = mock.CreateSlot("Шаблон");
        mock.ReInitProjectInfo();

        _ = await Should.ThrowAsync<ClaimWrongStatusException>(
            () => CreateService().MoveToSecondRole(oldClaim.GetId(), slot.GetId(), "вторая роль"));

        slot.ApprovedClaim.ShouldBeNull();
        oldClaim.ClaimStatus.ShouldBe(ClaimStatus.CheckedIn);
        SaveChangesCallCount.ShouldBe(0);
    }

    /// <summary>
    /// Выпадашка предлагает только свободных активных персонажей-игроков, но POST можно отправить
    /// и вручную. Занятому персонажу это стоило бы его утверждённой заявки.
    /// </summary>
    [Theory]
    [InlineData("busy")]
    [InlineData("npc")]
    [InlineData("inactive")]
    [InlineData("own")]
    public async Task MoveToSecondRole_ToUnavailableCharacter_Throws_AndDoesNotSave(string kind)
    {
        var (oldClaim, target) = CreateSecondRoleSetup();
        Claim? targetClaim = null;
        switch (kind)
        {
            // Своя же старая роль: на ней лежит утверждённая (зарегистрированная) заявка игрока.
            case "own":
                target = oldClaim.Character;
                targetClaim = oldClaim;
                break;
            case "busy":
                targetClaim = mock.CreateApprovedClaim(target, mock.Master);
                break;
            case "npc":
                target.CharacterType = CharacterType.NonPlayer;
                break;
            case "inactive":
                target.IsActive = false;
                break;
        }
        mock.ReInitProjectInfo();

        _ = await Should.ThrowAsync<ClaimTargetIsNotAcceptingClaims>(
            () => CreateService().MoveToSecondRole(oldClaim.GetId(), target.GetId(), "вторая роль"));

        target.ApprovedClaim.ShouldBe(targetClaim);
        oldClaim.ClaimStatus.ShouldBe(ClaimStatus.CheckedIn);
        SaveChangesCallCount.ShouldBe(0);
    }

    /// <summary>
    /// У игрока уже есть активная заявка на этого персонажа — рядом с ней появилась бы вторая,
    /// сразу утверждённая (#4744).
    /// </summary>
    [Fact]
    public async Task MoveToSecondRole_WhenPlayerAlreadyHasClaimOnTarget_Throws_AndDoesNotSave()
    {
        var (oldClaim, target) = CreateSecondRoleSetup();
        var existing = mock.CreateClaim(target, mock.Player);
        existing.ClaimStatus = ClaimStatus.AddedByUser;
        mock.ReInitProjectInfo();

        _ = await Should.ThrowAsync<ClaimAlreadyPresentException>(
            () => CreateService().MoveToSecondRole(oldClaim.GetId(), target.GetId(), "вторая роль"));

        target.ApprovedClaim.ShouldBeNull();
        oldClaim.ClaimStatus.ShouldBe(ClaimStatus.CheckedIn);
        SaveChangesCallCount.ShouldBe(0);
    }

    /// <summary>
    /// Вторую роль выдают на полигоне, когда приём заявок обычно закрыт, а роли раздаёт мастер. Эти
    /// причины мастер вправе обойти — включённая проверка (#4744) не должна ронять операцию.
    /// </summary>
    [Theory]
    [InlineData("claimsClosed")]
    [InlineData("invitationOnly")]
    [InlineData("otherPlayerClaim")]
    public async Task MoveToSecondRole_WhenMasterCanOverride_Succeeds(string kind)
    {
        var (oldClaim, target) = CreateSecondRoleSetup();
        switch (kind)
        {
            case "claimsClosed":
                mock.Project.IsAcceptingClaims = false;
                break;
            case "invitationOnly":
                target.IsAcceptingClaims = false;
                break;
            case "otherPlayerClaim":
                mock.CreateClaim(target, mock.Master).ClaimStatus = ClaimStatus.AddedByUser;
                break;
        }
        mock.ReInitProjectInfo();

        _ = await CreateService().MoveToSecondRole(oldClaim.GetId(), target.GetId(), "вторая роль");

        target.ApprovedClaim.ShouldNotBeNull().PlayerUserId.ShouldBe(mock.Player.UserId);
    }

    /// <summary>
    /// Цепочка ролей А → Б → В в проекте «только один персонаж». На шаге Б → В за игроком остаётся
    /// утверждённая заявка на выбывшую роль А — правило «только один персонаж» её не считает.
    /// </summary>
    [Fact]
    public async Task MoveToSecondRole_ThirdRole_WithStrictlyOneCharacter_Succeeds()
    {
        var first = mock.CreateCharacter("А");
        var firstClaim = mock.CreateApprovedClaim(first, mock.Player);
        first.InGame = false;
        var (secondClaim, third) = CreateSecondRoleSetup();
        mock.ProjectInfo.ClaimSettings.StrictlyOneCharacter.ShouldBeTrue();

        _ = await CreateService().MoveToSecondRole(secondClaim.GetId(), third.GetId(), "третья роль");

        firstClaim.ClaimStatus.ShouldBe(ClaimStatus.Approved);
        secondClaim.ClaimStatus.ShouldBe(ClaimStatus.Approved);
        third.ApprovedClaim.ShouldNotBeNull().PlayerUserId.ShouldBe(mock.Player.UserId);
    }

    /// <summary>
    /// Разрешение на чувствительные данные переносится со старой заявки: его даёт игрок, а мастер за
    /// него не может, так что иначе проект потребовал бы паспорт заново у того же игрока.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MoveToSecondRole_CarriesSensitiveDataPermissionOver(bool allowed)
    {
        var (oldClaim, target) = CreateSecondRoleSetup();
        oldClaim.PlayerAllowedSenstiveData = allowed;

        _ = await CreateService().MoveToSecondRole(oldClaim.GetId(), target.GetId(), "вторая роль");

        NewClaimBesides(oldClaim).PlayerAllowedSenstiveData.ShouldBe(allowed);
    }

    /// <summary>
    /// Возврат <c>CheckedIn</c> → <c>Approved</c> не должен затирать <c>MasterAcceptedDate</c>: он
    /// виден в отчётах. Поэтому переход идёт через <c>ChangeStatusKeepingTimestamps</c>.
    /// </summary>
    [Fact]
    public async Task MoveToSecondRole_KeepsMasterAcceptedDateOfOldClaim()
    {
        var (oldClaim, target) = CreateSecondRoleSetup();
        var acceptedAt = new DateTime(2020, 5, 1, 12, 0, 0, DateTimeKind.Utc);
        oldClaim.MasterAcceptedDate = acceptedAt;

        _ = await CreateService().MoveToSecondRole(oldClaim.GetId(), target.GetId(), "вторая роль");

        oldClaim.MasterAcceptedDate.ShouldBe(acceptedAt);
    }

    /// <summary>
    /// Уведомлений два: по старой заявке (выход из игры) и по новой (вторая роль).
    /// </summary>
    /// <remarks>
    /// До миграции комментарий к новой заявке создавался молча, и этот тест фиксировал ответ
    /// «не слать». По ревью #4840 молчание снято: заглушать его не за что, комментарии второй роли
    /// ведут себя как все прочие. Порядок следует порядку создания — сначала старая заявка.
    /// </remarks>
    [Fact]
    public async Task MoveToSecondRole_NotifiesAboutBothClaims()
    {
        var (oldClaim, target) = CreateSecondRoleSetup();

        var newClaimId = await CreateService().MoveToSecondRole(oldClaim.GetId(), target.GetId(), "вторая роль");

        SentNotifications.Count.ShouldBe(2);

        var outOfGame = SentNotifications[0].ShouldBeOfType<ClaimSimpleChangedNotification>();
        outOfGame.ClaimId.ShouldBe(oldClaim.GetId());
        outOfGame.CommentExtraAction.ShouldBe(CommentExtraAction.OutOfGame);
        outOfGame.AnotherCharacterId.ShouldBe(target.GetId());

        var secondRole = SentNotifications[1].ShouldBeOfType<ClaimSimpleChangedNotification>();
        secondRole.CommentExtraAction.ShouldBe(CommentExtraAction.SecondRole);
        secondRole.ClaimId.ClaimId.ShouldBe(newClaimId);

        SentInviteNotifications.ShouldBeEmpty();
        SentRoomNotifications.ShouldBeEmpty();
    }

    /// <summary>
    /// Отметки времени у новой заявки проставляются — до миграции она создавалась мимо
    /// <c>CommentHelper</c> и выглядела «без активности», что искажало индикаторы непрочитанного.
    /// </summary>
    [Fact]
    public async Task MoveToSecondRole_SetsClaimTimesOnNewClaim()
    {
        var (oldClaim, target) = CreateSecondRoleSetup();

        _ = await CreateService().MoveToSecondRole(oldClaim.GetId(), target.GetId(), "вторая роль");

        var newClaim = NewClaimBesides(oldClaim);
        newClaim.LastMasterCommentAt.ShouldNotBeNull();
        newClaim.LastVisibleMasterCommentAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task MoveToSecondRole_OfClaimNotCheckedIn_Throws_AndDoesNotSave()
    {
        var claim = CreateClaim(ClaimStatus.Approved);
        var target = mock.CreateCharacter("Петя");
        mock.ReInitProjectInfo();

        _ = await Should.ThrowAsync<ClaimWrongStatusException>(
            () => CreateService().MoveToSecondRole(claim.GetId(), target.GetId(), "вторая роль"));

        claim.ClaimStatus.ShouldBe(ClaimStatus.Approved);
        mock.Project.Claims.ShouldHaveSingleItem().ShouldBe(claim);
        SaveChangesCallCount.ShouldBe(0);
        SentNotifications.ShouldBeEmpty();
    }

    [Fact]
    public async Task MoveToSecondRole_ToCharacterOfAnotherProject_Throws_AndDoesNotSave()
    {
        var (oldClaim, target) = CreateSecondRoleSetup();
        var alienClaimId = new ClaimIdentification(
            new ProjectIdentification(ProjectId.Value + 1), oldClaim.ClaimId);

        _ = await Should.ThrowAsync<InvalidOperationException>(
            () => CreateService().MoveToSecondRole(alienClaimId, target.GetId(), "вторая роль"));

        oldClaim.ClaimStatus.ShouldBe(ClaimStatus.CheckedIn);
        SaveChangesCallCount.ShouldBe(0);
        SentNotifications.ShouldBeEmpty();
    }

    /// <summary>
    /// Права перенесены как есть: нужен любой мастерский доступ (<c>//TODO Specific right</c>).
    /// Игроку операция недоступна.
    /// </summary>
    [Fact]
    public async Task MoveToSecondRole_ByPlayer_Throws_AndDoesNotSave()
    {
        var (oldClaim, target) = CreateSecondRoleSetup();

        _ = await Should.ThrowAsync<NoAccessToProjectException>(
            () => CreateService(mock.Player.UserId)
                .MoveToSecondRole(oldClaim.GetId(), target.GetId(), "вторая роль"));

        oldClaim.ClaimStatus.ShouldBe(ClaimStatus.CheckedIn);
        oldClaim.Character.InGame.ShouldBeTrue();
        SaveChangesCallCount.ShouldBe(0);
        SentNotifications.ShouldBeEmpty();
    }

    #endregion

    #region AutoApproveMyClaim

    /// <summary>
    /// Кнопка «Автопринять мою заявку»: кандидат без блокеров принимается сразу — как при подаче,
    /// утверждает ответственный мастер под имперсонацией.
    /// </summary>
    [Fact]
    public async Task AutoApproveMyClaim_ApprovesReadyClaim()
    {
        mock.Project.Details.AutoAcceptClaims = true;
        var claim = CreateClaim(ClaimStatus.AddedByUser, toSlot: true);

        await CreateService(mock.Player.UserId).AutoApproveMyClaim(claim.GetId());

        claim.ClaimStatus.ShouldBe(ClaimStatus.Approved);
        impersonateAccessor.Impersonated.ShouldBe([mock.Master.GetId()]);
        impersonateAccessor.StopCount.ShouldBe(1);
    }

    [Fact]
    public async Task AutoApproveMyClaim_ByAnotherUser_Throws_AndDoesNotSave()
    {
        mock.Project.Details.AutoAcceptClaims = true;
        var claim = CreateClaim(ClaimStatus.AddedByUser, toSlot: true);

        _ = await Should.ThrowAsync<PlayerOnlyException>(
            () => CreateService().AutoApproveMyClaim(claim.GetId()));

        claim.ClaimStatus.ShouldBe(ClaimStatus.AddedByUser);
        SaveChangesCallCount.ShouldBe(0);
        impersonateAccessor.Impersonated.ShouldBeEmpty();
    }

    /// <summary>
    /// Блокер остался (например, между показом кнопки и кликом лимит шаблона исчерпался) —
    /// автоприём молча не срабатывает: игрок снова увидит в виджете, что ему мешает.
    /// </summary>
    [Fact]
    public async Task AutoApproveMyClaim_WithBlocker_LeavesClaimAsIs()
    {
        mock.Project.Details.AutoAcceptClaims = true;
        var claim = CreateClaim(ClaimStatus.AddedByUser, toSlot: true);
        var validator = FixedValidator(
            [new ClaimProblem(ClaimProblemType.SlotExhausted, ProblemSeverity.Warning)]);

        await CreateService(mock.Player.UserId, validator).AutoApproveMyClaim(claim.GetId());

        claim.ClaimStatus.ShouldBe(ClaimStatus.AddedByUser);
        SaveChangesCallCount.ShouldBe(0);
        impersonateAccessor.Impersonated.ShouldBeEmpty();
    }

    /// <summary>Не-кандидату (заявка на обычного персонажа) автоприём не положен.</summary>
    [Fact]
    public async Task AutoApproveMyClaim_WhenNotCandidate_DoesNothing()
    {
        mock.Project.Details.AutoAcceptClaims = true;
        var claim = CreateClaim(ClaimStatus.AddedByUser);

        await CreateService(mock.Player.UserId).AutoApproveMyClaim(claim.GetId());

        claim.ClaimStatus.ShouldBe(ClaimStatus.AddedByUser);
        SaveChangesCallCount.ShouldBe(0);
    }

    #endregion
}
