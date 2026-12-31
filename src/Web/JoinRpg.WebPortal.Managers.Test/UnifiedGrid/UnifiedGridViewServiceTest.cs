using JoinRpg.Common.WebComponents;
using JoinRpg.Data.Interfaces;
using JoinRpg.Data.Interfaces.Claims;
using JoinRpg.DataModel;
using JoinRpg.DataModel.Mocks;
using JoinRpg.Domain;
using JoinRpg.Domain.Problems;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.DomainTypes.Characters.Claims.Finances;
using JoinRpg.Web.Claims.UnifiedGrid;
using JoinRpg.WebPortal.Managers.UnifiedGrid;

namespace JoinRpg.WebPortal.Managers.Test.UnifiedGrid;

/// <summary>
/// Объединённый грид (ADR027) работает поверх доменного агрегата (ADR013): отбор персонажей и заявок
/// под выбранный фильтр считается в памяти. Сами правила статусов — в <c>UnifiedGridStatusTest</c>,
/// здесь — скоуп и сборка строк.
/// </summary>
public class UnifiedGridViewServiceTest
{
    private MockedProject Mock { get; } = new MockedProject();

    /// <summary>Последний фейк репозитория — по нему видно, о чём сервис его попросил.</summary>
    private FakeCharacterInfoRepository characterInfoRepository = null!;

    /// <summary>Какие проблемы у заявки; по умолчанию — никаких.</summary>
    private Func<ClaimInfo, IEnumerable<ClaimProblem>> problemsOf = _ => [];

    /// <summary>Непрочитанные комментарии по обсуждению; по умолчанию — никаких.</summary>
    private Dictionary<CommentDiscussionId, int> unread = [];

    private async Task<IReadOnlyCollection<UgItemViewModel>> GetItems(
        UgStatusFilterView filter,
        UgScopeView scope = UgScopeView.Captain,
        int? userId = null,
        FakeCaptainRulesRepository? captainRules = null,
        UgProblemFilterView problems = UgProblemFilterView.None)
        => (await GetPage(filter, scope, userId, captainRules, problems: problems)).Items;

    private async Task<UgPageViewModel> GetPage(
        UgStatusFilterView filter,
        UgScopeView scope = UgScopeView.Captain,
        int? userId = null,
        FakeCaptainRulesRepository? captainRules = null,
        int page = 1,
        UgProblemFilterView problems = UgProblemFilterView.None,
        CharacterGroupIdentification? group = null,
        UserIdentification? responsible = null)
    {
        characterInfoRepository = new FakeCharacterInfoRepository(Mock);
        IUnifiedGridClient service = CreateService(scope, userId, captainRules);

        return await service.GetGrid(Mock.ProjectInfo.ProjectId, scope, new UgFilterView(filter, problems, group, responsible), page);
    }

    private UnifiedGridViewService CreateService(
        UgScopeView scope = UgScopeView.Captain,
        int? userId = null,
        FakeCaptainRulesRepository? captainRules = null,
        FakeUserRepository? userRepository = null)
        => new UnifiedGridViewService(
            new FakeCurrentUserAccessor(userId ?? Mock.Master.UserId),
            captainRules ?? new FakeCaptainRulesRepository(Mock),
            new FakeProjectMetadataRepository(Mock),
            characterInfoRepository,
            // Капитан проблем не видит — значит, ни профили игроков, ни валидатор ему не нужны.
            scope == UgScopeView.Master
                ? userRepository ?? new FakeUserRepository(Mock)
                : userRepository ?? FakeUserRepository.MustNotBeCalled("капитан проблем не видит"),
            new FuncProblemValidator(context => scope == UgScopeView.Master
                ? problemsOf(context)
                : throw new InvalidOperationException("капитан проблем не видит")),
            new FakeUnreadRepository(unread, scope == UgScopeView.Master));

    /// <summary>
    /// Архив и «Все» — виды, которым нужны удалённые персонажи (архиву заодно и живые — ради их
    /// отклонённых заявок); остальным удалённых не надо даже загружать.
    /// </summary>
    [Theory]
    [InlineData(UgScopeView.Captain, UgStatusFilterView.Active, CharacterStatusSpec.Active)]
    [InlineData(UgScopeView.Captain, UgStatusFilterView.Vacant, CharacterStatusSpec.Active)]
    [InlineData(UgScopeView.Captain, UgStatusFilterView.Discussion, CharacterStatusSpec.Active)]
    [InlineData(UgScopeView.Captain, UgStatusFilterView.Approved, CharacterStatusSpec.Active)]
    [InlineData(UgScopeView.Captain, UgStatusFilterView.OnHold, CharacterStatusSpec.Active)]
    [InlineData(UgScopeView.Captain, UgStatusFilterView.Archive, CharacterStatusSpec.Any)]
    [InlineData(UgScopeView.Captain, UgStatusFilterView.All, CharacterStatusSpec.Any)]
    [InlineData(UgScopeView.Master, UgStatusFilterView.Active, CharacterStatusSpec.Active)]
    [InlineData(UgScopeView.Master, UgStatusFilterView.Vacant, CharacterStatusSpec.Active)]
    [InlineData(UgScopeView.Master, UgStatusFilterView.Discussion, CharacterStatusSpec.Active)]
    [InlineData(UgScopeView.Master, UgStatusFilterView.Approved, CharacterStatusSpec.Active)]
    [InlineData(UgScopeView.Master, UgStatusFilterView.OnHold, CharacterStatusSpec.Active)]
    [InlineData(UgScopeView.Master, UgStatusFilterView.Archive, CharacterStatusSpec.Any)]
    [InlineData(UgScopeView.Master, UgStatusFilterView.All, CharacterStatusSpec.Any)]
    public async Task RepositoryIsAskedForRightCharacters(UgScopeView scope, UgStatusFilterView filter, CharacterStatusSpec expected)
    {
        _ = await GetItems(filter, scope);

        characterInfoRepository.RequestedSpec.ShouldBe(expected);
    }

    private async Task<IReadOnlyCollection<string>> GetNames(UgStatusFilterView filter, UgProblemFilterView problems = UgProblemFilterView.None)
        => [.. (await GetPage(filter, problems: problems)).Items.Select(item => item.Character.Name.Name)];

    [Fact]
    public async Task ActiveShowsActiveCharacter()
        => (await GetNames(UgStatusFilterView.Active)).ShouldContain(Mock.Character.CharacterName);

    [Fact]
    public async Task ActiveHidesDeletedCharacter()
    {
        var deleted = Mock.CreateCharacter("deleted");
        deleted.IsActive = false;

        (await GetNames(UgStatusFilterView.Active)).ShouldNotContain(deleted.CharacterName);
    }

    [Fact]
    public async Task VacantHidesNpcAndBusyCharacter()
    {
        var npc = Mock.CreateCharacter("npc");
        npc.CharacterType = CharacterType.NonPlayer;
        var busy = Mock.CreateCharacter("busy");
        _ = Mock.CreateApprovedClaim(busy, Mock.Player);

        var names = await GetNames(UgStatusFilterView.Vacant);

        names.ShouldNotContain(npc.CharacterName);
        names.ShouldNotContain(busy.CharacterName);
        names.ShouldContain(Mock.Character.CharacterName);
    }

    [Fact]
    public async Task DiscussionShowsOnlyCharactersWithActiveClaims()
    {
        var discussed = Mock.CreateCharacter("discussed");
        _ = Mock.CreateClaim(discussed, Mock.Player);

        var names = await GetNames(UgStatusFilterView.Discussion);

        names.ShouldBe([discussed.CharacterName]);
    }

    [Fact]
    public async Task DiscussionHidesCharacterWithApprovedClaim()
    {
        var busy = Mock.CreateCharacter("busy");
        _ = Mock.CreateApprovedClaim(busy, Mock.Player);

        (await GetNames(UgStatusFilterView.Discussion)).ShouldNotContain(busy.CharacterName);
    }

    [Fact]
    public async Task ArchiveShowsDeletedCharacterWithDeclinedClaim()
    {
        var deleted = Mock.CreateCharacter("deleted");
        deleted.IsActive = false;
        var claim = Mock.CreateClaim(deleted, Mock.Player);
        claim.ClaimStatus = ClaimStatus.DeclinedByMaster;

        (await GetNames(UgStatusFilterView.Archive)).ShouldBe([deleted.CharacterName]);
    }

    [Fact]
    public async Task ArchiveShowsDeletedCharacterWithoutClaims()
    {
        var deleted = Mock.CreateCharacter("deleted");
        deleted.IsActive = false;

        (await GetNames(UgStatusFilterView.Archive)).ShouldBe([deleted.CharacterName]);
    }

    /// <summary>
    /// Отклонённая заявка на живого персонажа — тоже архив: раньше архив грузил только удалённых
    /// персонажей, и такие заявки капитан не видел нигде.
    /// </summary>
    [Fact]
    public async Task ArchiveShowsDeclinedClaimOfActiveCharacter()
    {
        var character = Mock.CreateCharacter("active with declined");
        _ = Mock.CreateClaim(character, Mock.Player);
        var declined = Mock.CreateClaim(character, Mock.Master);
        declined.ClaimStatus = ClaimStatus.DeclinedByMaster;

        var item = (await GetItems(UgStatusFilterView.Archive)).ShouldHaveSingleItem();

        item.Character.Name.Name.ShouldBe(character.CharacterName);
        item.Claims.Select(c => c.ClaimId).ShouldBe([declined.GetId()]);
    }

    [Fact]
    public async Task ArchiveHidesActiveCharacterWithoutInactiveClaims()
    {
        var character = Mock.CreateCharacter("active");
        _ = Mock.CreateClaim(character, Mock.Player);

        (await GetNames(UgStatusFilterView.Archive)).ShouldBeEmpty();
    }

    /// <summary>
    /// Агрегат несёт все заявки персонажа, поэтому в грид попадают только отобранные фильтром:
    /// в обычных видах — активные, в архиве — отклонённые и отозванные (а у удалённого персонажа
    /// — все).
    /// </summary>
    [Fact]
    public async Task OnlyActiveClaimsAreShown()
    {
        var character = Mock.CreateCharacter("with claims");
        var active = Mock.CreateClaim(character, Mock.Player);
        var declined = Mock.CreateClaim(character, Mock.Master);
        declined.ClaimStatus = ClaimStatus.DeclinedByUser;

        var item = (await GetItems(UgStatusFilterView.Active))
            .Single(x => x.Character.Name.Name == character.CharacterName);

        item.Claims.Select(c => c.ClaimId).ShouldBe([active.GetId()]);
    }

    [Fact]
    public async Task ArchiveShowsAllClaimsOfDeletedCharacter()
    {
        var character = Mock.CreateCharacter("archived");
        character.IsActive = false;
        var onHold = Mock.CreateClaim(character, Mock.Player);
        onHold.ClaimStatus = ClaimStatus.OnHold;
        var declined = Mock.CreateClaim(character, Mock.Master);
        declined.ClaimStatus = ClaimStatus.DeclinedByUser;

        var item = (await GetItems(UgStatusFilterView.Archive))
            .Single(x => x.Character.Name.Name == character.CharacterName);

        item.Claims.Select(c => c.ClaimId).ShouldBe([onHold.GetId(), declined.GetId()], ignoreOrder: true);
    }

    /// <summary>
    /// Лист ожидания живого персонажа — не архив, хотя заявка там и неактивна.
    /// </summary>
    [Fact]
    public async Task ArchiveHidesOnHoldClaimOfActiveCharacter()
    {
        var character = Mock.CreateCharacter("active with waiting list");
        _ = Mock.CreateApprovedClaim(character, Mock.Player);
        var onHold = Mock.CreateClaim(character, Mock.Master);
        onHold.ClaimStatus = ClaimStatus.OnHold;

        (await GetNames(UgStatusFilterView.Archive)).ShouldBeEmpty();
    }

    #region Статусы «Приняты», «Лист ожидания», «Все» (ADR027 §2, шаг 5)

    /// <summary>
    /// «Приняты» показывают занятых персонажей и только принятую заявку: соседняя обсуждаемая
    /// сюда не попадает, а вакансии (в том числе Mock.Character без заявок) не попадают вовсе.
    /// </summary>
    [Fact]
    public async Task ApprovedShowsOnlyApprovedClaimOfBusyCharacter()
    {
        var busy = Mock.CreateCharacter("busy");
        var approved = Mock.CreateApprovedClaim(busy, Mock.Player);
        _ = Mock.CreateClaim(busy, Mock.Master);

        var item = (await GetItems(UgStatusFilterView.Approved)).ShouldHaveSingleItem();

        item.Character.Name.Name.ShouldBe(busy.CharacterName);
        item.Claims.Select(c => c.ClaimId).ShouldBe([approved.GetId()]);
    }

    /// <summary>
    /// «Лист ожидания» показывают живых персонажей с OnHold-заявками и только эти заявки:
    /// принятая соседка не видна, персонаж без OnHold-заявок (занятый или вакансия) — тоже.
    /// </summary>
    [Fact]
    public async Task OnHoldShowsOnlyOnHoldClaims()
    {
        var withWaitingList = Mock.CreateCharacter("with waiting list");
        _ = Mock.CreateApprovedClaim(withWaitingList, Mock.Player);
        var onHold = Mock.CreateClaim(withWaitingList, Mock.Master);
        onHold.ClaimStatus = ClaimStatus.OnHold;
        var busy = Mock.CreateCharacter("busy without waiting list");
        _ = Mock.CreateApprovedClaim(busy, Mock.Player);

        var item = (await GetItems(UgStatusFilterView.OnHold)).ShouldHaveSingleItem();

        item.Character.Name.Name.ShouldBe(withWaitingList.CharacterName);
        item.Claims.Select(c => c.ClaimId).ShouldBe([onHold.GetId()]);
    }

    /// <summary>
    /// «Все» показывают и удалённых персонажей, и все заявки — активные и неактивные, у живых
    /// и у удалённых.
    /// </summary>
    [Fact]
    public async Task AllShowsDeletedCharactersAndAllTheirClaims()
    {
        var deleted = Mock.CreateCharacter("deleted");
        deleted.IsActive = false;
        var declined = Mock.CreateClaim(deleted, Mock.Player);
        declined.ClaimStatus = ClaimStatus.DeclinedByMaster;
        var live = Mock.CreateCharacter("live");
        var active = Mock.CreateClaim(live, Mock.Player);

        var items = await GetItems(UgStatusFilterView.All);

        items.Select(item => item.Character.Name.Name)
            .ShouldBe([deleted.CharacterName, live.CharacterName, Mock.Character.CharacterName], ignoreOrder: true);
        items.Single(item => item.Character.Name.Name == deleted.CharacterName)
            .Claims.Select(c => c.ClaimId).ShouldBe([declined.GetId()]);
        items.Single(item => item.Character.Name.Name == live.CharacterName)
            .Claims.Select(c => c.ClaimId).ShouldBe([active.GetId()]);
    }

    #endregion

    [Fact]
    public async Task ClaimCarriesPlayerAndResponsibleMaster()
    {
        var character = Mock.CreateCharacter("with claim");
        _ = Mock.CreateClaim(character, Mock.Player);

        var claim = (await GetItems(UgStatusFilterView.Active))
            .Single(x => x.Character.Name.Name == character.CharacterName)
            .Claims
            .Single();

        claim.Player!.UserId.ShouldBe(new UserIdentification(Mock.Player.UserId));
        claim.Responsible!.UserId.ShouldBe(new UserIdentification(Mock.Master.UserId));
    }

    /// <summary>
    /// Доступность в кабинете капитана считают те же правила, что и в сетке ролей: у свободной
    /// роли кнопка «Заявиться» есть, а в проекте с закрытым приёмом заявок — нет (issue #4766).
    /// </summary>
    [Fact]
    public async Task FreeCharacterIsAvailableToApply()
    {
        var item = (await GetItems(UgStatusFilterView.Active))
            .Single(x => x.Character.Name.Name == Mock.Character.CharacterName);

        item.Character.ApplyStatus.IsAvailable.ShouldBeTrue();
    }

    [Fact]
    public async Task ClaimsClosedMakesCharacterUnavailableToApply()
    {
        Mock.Project.IsAcceptingClaims = false;
        Mock.ReInitProjectInfo();
        Mock.ProjectInfo.ProjectStatus.ShouldBe(ProjectLifecycleStatus.ActiveClaimsClosed);

        var item = (await GetItems(UgStatusFilterView.Active))
            .Single(x => x.Character.Name.Name == Mock.Character.CharacterName);

        item.Character.ApplyStatus.IsAvailable.ShouldBeFalse();
    }

    [Fact]
    public async Task NoCaptainRulesMeansEmptyGrid()
        => (await GetItems(
            UgStatusFilterView.Active,
            userId: Mock.Player.UserId,
            captainRules: new FakeCaptainRulesRepository(Mock, hasRules: false)))
            .ShouldBeEmpty();

    /// <summary>
    /// Капитан видит только поддеревья групп из своих правил.
    /// </summary>
    [Fact]
    public async Task CaptainSeesOnlyRuleGroups()
    {
        var inGroup = Mock.CreateCharacter("in group");
        inGroup.ParentCharacterGroupIds = [Mock.Group.CharacterGroupId];

        var names = (await GetItems(
            UgStatusFilterView.Active,
            captainRules: new FakeCaptainRulesRepository(Mock, groupId: Mock.Group.CharacterGroupId)))
            .Select(item => item.Character.Name.Name);

        names.ShouldBe([inGroup.CharacterName]);
    }

    /// <summary>
    /// Капитан, который не мастер, видит и непубличных персонажей своей команды: права ему даёт
    /// правило капитана, а не доступ мастера.
    /// </summary>
    [Fact]
    public async Task CaptainWhoIsNotMasterSeesHiddenCharacter()
    {
        var hidden = Mock.CreateCharacter("hidden");
        hidden.IsPublic = false;

        (await GetItems(UgStatusFilterView.Active, userId: Mock.Player.UserId))
            .Select(item => item.Character.Name.Name)
            .ShouldContain(hidden.CharacterName);
    }

    /// <summary>
    /// Скрытый игрок не делает скрытым самого персонажа: пометка «скрыт от игроков» — только непубличным.
    /// </summary>
    [Theory]
    [InlineData(true, true, ViewMode.Show)]
    [InlineData(false, false, ViewMode.ShowAsPrivate)]
    public async Task OnlyPrivateCharacterIsMarkedAsHidden(bool isPublic, bool hidePlayer, ViewMode expected)
    {
        var character = Mock.CreateCharacter("character");
        character.IsPublic = isPublic;
        character.HidePlayerForCharacter = hidePlayer;

        (await GetItems(UgStatusFilterView.Active, UgScopeView.Master))
            .Single(item => item.Character.Name.Name == character.CharacterName)
            .Character.Name.ViewMode.ShouldBe(expected);
    }

    /// <summary>
    /// Мастеру правила капитана не нужны: он видит весь проект.
    /// </summary>
    [Fact]
    public async Task MasterSeesWholeProject()
        => (await GetItems(
            UgStatusFilterView.Active,
            UgScopeView.Master,
            captainRules: new FakeCaptainRulesRepository(Mock, hasRules: false)))
            .Select(item => item.Character.Name.Name)
            .ShouldContain(Mock.Character.CharacterName);

    /// <summary>
    /// Мастерский скоуп просит страница, но права проверяет сервер: капитан, не мастер, через него
    /// весь проект не увидит.
    /// </summary>
    [Fact]
    public async Task MasterScopeRequiresMasterAccess()
        => (await GetItems(UgStatusFilterView.Active, UgScopeView.Master, userId: Mock.Player.UserId))
            .ShouldBeEmpty();

    /// <summary>
    /// Свежие заявки — наверх, как в старом гриде мастера; персонажи без показанных заявок — в конце,
    /// по имени.
    /// </summary>
    [Fact]
    public async Task SortedByUpdateDateThenByName()
    {
        // Алфавит идёт против даты — иначе тест прошёл бы и с сортировкой по имени.
        var old = Mock.CreateCharacter("a old");
        Mock.CreateClaim(old, Mock.Player).CreateDate = At(1);
        var fresh = Mock.CreateCharacter("z fresh");
        Mock.CreateClaim(fresh, Mock.Player).CreateDate = At(2);
        var vacantB = Mock.CreateCharacter("b vacant");
        var vacantA = Mock.CreateCharacter("a vacant");

        var names = await GetNames(UgStatusFilterView.Active);

        names.ShouldBe([fresh.CharacterName, old.CharacterName, vacantA.CharacterName, vacantB.CharacterName, Mock.Character.CharacterName]);
    }

    /// <summary>
    /// Дата персонажа — самая свежая из его заявок: одна старая заявка его вниз не тянет.
    /// </summary>
    [Fact]
    public async Task CharacterDateIsItsFreshestClaim()
    {
        var neighbour = Mock.CreateCharacter("a neighbour");
        Mock.CreateClaim(neighbour, Mock.Player).CreateDate = At(2);
        var twoClaims = Mock.CreateCharacter("b two claims");
        Mock.CreateClaim(twoClaims, Mock.Player).CreateDate = At(1);
        Mock.CreateClaim(twoClaims, Mock.Master).CreateDate = At(3);

        (await GetNames(UgStatusFilterView.Discussion)).ShouldBe([twoClaims.CharacterName, neighbour.CharacterName]);
    }

    /// <summary>
    /// При одинаковых имени и дате порядок задаёт id — иначе страницы теряли бы и дублировали строки.
    /// </summary>
    [Fact]
    public async Task SameNamesOrderedById()
    {
        var first = Mock.CreateCharacter("Стражник");
        var second = Mock.CreateCharacter("Стражник");

        var ids = (await GetItems(UgStatusFilterView.Active))
            .Where(item => item.Character.Name.Name == "Стражник")
            .Select(item => item.Character.Name.CharacterId.CharacterId);

        ids.ShouldBe([first.CharacterId, second.CharacterId]);
    }

    private static DateTime At(int month) => new(2026, month, 1, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// Страница режется по персонажам, а номер за пределами диапазона прижимается к последней странице.
    /// </summary>
    [Fact]
    public async Task PagesAreCutByCharacters()
    {
        for (var i = 0; i < UnifiedGridViewService.PageSize; i++)
        {
            _ = Mock.CreateCharacter($"character {i:D3}");
        }
        var total = UnifiedGridViewService.PageSize + 1; // плюс Mock.Character

        var first = await GetPage(UgStatusFilterView.Active);
        var beyond = await GetPage(UgStatusFilterView.Active, page: 10);

        first.Items.Count.ShouldBe(UnifiedGridViewService.PageSize);
        first.TotalPages.ShouldBe(2);
        first.TotalCharacters.ShouldBe(total);
        beyond.Page.ShouldBe(2);
        beyond.Items.ShouldHaveSingleItem();
        first.Items.Concat(beyond.Items).Select(item => item.Character.Name.CharacterId).Distinct().Count().ShouldBe(total);
    }

    [Theory]
    [InlineData(-5)]
    [InlineData(0)]
    public async Task PageBeforeFirstIsFirst(int page)
        => (await GetPage(UgStatusFilterView.Active, page: page)).Page.ShouldBe(1);

    [Fact]
    public async Task EmptyGridIsOnePageWithoutItems()
    {
        var page = await GetPage(
            UgStatusFilterView.Active,
            captainRules: new FakeCaptainRulesRepository(Mock, hasRules: false),
            page: 3);

        page.Items.ShouldBeEmpty();
        page.Page.ShouldBe(1);
        page.TotalPages.ShouldBe(0);
        page.TotalCharacters.ShouldBe(0);
    }

    #region Проблемы (ADR027 §1, §2)

    private static readonly ClaimProblem Warning = new(ClaimProblemType.ClaimNeverAnswered, ProblemSeverity.Warning, "warning");
    private static readonly ClaimProblem Hint = new(ClaimProblemType.FeePaidPartially, ProblemSeverity.Hint, "hint");

    private void ProblemsFor(params (DataModel.Claim Claim, ClaimProblem Problem)[] problems)
        => problemsOf = context => problems.Where(p => p.Claim.GetId() == context.ClaimId).Select(p => p.Problem);

    private UgClaimViewModel ClaimRow(IEnumerable<UgItemViewModel> items, DataModel.Claim claim)
        => items.SelectMany(item => item.Claims).Single(c => c.ClaimId == claim.GetId());

    /// <summary>
    /// В колонку попадают все проблемы, включая подсказки, — как в старом гриде мастера.
    /// </summary>
    [Fact]
    public async Task MasterSeesAllProblemsOfClaim()
    {
        var character = Mock.CreateCharacter("with claim");
        var claim = Mock.CreateClaim(character, Mock.Player);
        ProblemsFor((claim, Warning), (claim, Hint));

        var row = ClaimRow(await GetItems(UgStatusFilterView.Active, UgScopeView.Master), claim);

        row.Problems.ShouldNotBeNull().Select(p => p.ProblemType)
            .ShouldBe([ClaimProblemType.ClaimNeverAnswered, ClaimProblemType.FeePaidPartially], ignoreOrder: true);
    }

    /// <summary>Капитан проблем не видит: финансовые и мастерские ему ни к чему.</summary>
    [Fact]
    public async Task CaptainDoesNotGetProblems()
    {
        var character = Mock.CreateCharacter("with claim");
        var claim = Mock.CreateClaim(character, Mock.Player);
        ProblemsFor((claim, Warning));

        ClaimRow(await GetItems(UgStatusFilterView.Active), claim).Problems.ShouldBeNull();
    }

    /// <summary>
    /// «Есть проблемы» оставляет заявки с проблемами от предупреждения; персонаж, у которого таких
    /// заявок нет, из грида пропадает, даже если у него есть подсказки.
    /// </summary>
    [Fact]
    public async Task WithProblemsKeepsClaimsWithWarnings()
    {
        var mixed = Mock.CreateCharacter("mixed");
        var withWarning = Mock.CreateClaim(mixed, Mock.Player);
        _ = Mock.CreateClaim(mixed, Mock.Master);
        var hintOnly = Mock.CreateCharacter("hint only");
        var withHint = Mock.CreateClaim(hintOnly, Mock.Player);
        ProblemsFor((withWarning, Warning), (withHint, Hint));

        var items = await GetItems(UgStatusFilterView.Active, UgScopeView.Master, problems: UgProblemFilterView.WithProblems);

        var item = items.ShouldHaveSingleItem();
        item.Character.Name.Name.ShouldBe(mixed.CharacterName);
        item.Claims.Select(c => c.ClaimId).ShouldBe([withWarning.GetId()]);
    }

    /// <summary>Капитанский грид фильтр по проблемам не применяет: проблем в нём нет.</summary>
    [Theory]
    [InlineData(UgProblemFilterView.WithProblems)]
    [InlineData(UgProblemFilterView.Finance)]
    [InlineData(UgProblemFilterView.PlayerToFill)]
    public async Task ProblemFilterForCaptainThrows(UgProblemFilterView problems)
        => (await Should.ThrowAsync<InvalidOperationException>(
                () => GetNames(UgStatusFilterView.Discussion, problems)))
            .Message.ShouldContain("только в мастерском скоупе");

    /// <summary>
    /// Валидируются только показанные заявки и по одному разу: отклонённая заявка в «Активных» не
    /// видна, и считать её проблемы незачем.
    /// </summary>
    [Fact]
    public async Task OnlyShownClaimsAreValidatedOnce()
    {
        var character = Mock.CreateCharacter("with claims");
        var active = Mock.CreateClaim(character, Mock.Player);
        var declined = Mock.CreateClaim(character, Mock.Master);
        declined.ClaimStatus = ClaimStatus.DeclinedByMaster;
        var validated = new List<ClaimIdentification>();
        problemsOf = context =>
        {
            validated.Add(context.ClaimId);
            return [];
        };

        _ = await GetItems(UgStatusFilterView.Active, UgScopeView.Master);

        validated.ShouldBe([active.GetId()]);
    }

    /// <summary>
    /// Без фильтра по проблемам проблемы считаются только для текущей страницы: это самая дорогая
    /// часть запроса (профили игроков, проверки полей), а сортировке они не нужны.
    /// </summary>
    [Fact]
    public async Task WithoutFilterOnlyPageIsValidated()
    {
        for (var i = 0; i < UnifiedGridViewService.PageSize + 5; i++)
        {
            _ = Mock.CreateClaim(Mock.CreateCharacter($"character {i:D3}"), Mock.Player);
        }
        var validated = 0;
        problemsOf = _ =>
        {
            validated++;
            return [];
        };

        _ = await GetItems(UgStatusFilterView.Discussion, UgScopeView.Master);

        validated.ShouldBe(UnifiedGridViewService.PageSize);
    }

    /// <summary>
    /// С фильтром по проблемам персонаж без заявок (вакансия) пропадает: проблем у него нет.
    /// </summary>
    [Theory]
    [InlineData(UgProblemFilterView.WithProblems)]
    [InlineData(UgProblemFilterView.Finance)]
    [InlineData(UgProblemFilterView.PlayerToFill)]
    public async Task ProblemFilterHidesVacancies(UgProblemFilterView problems)
        => (await GetItems(UgStatusFilterView.Vacant, UgScopeView.Master, problems: problems)).ShouldBeEmpty();

    /// <summary>Мастерский скоуп без доступа мастера пуст и в профили игроков не ходит.</summary>
    [Fact]
    public async Task MasterScopeWithoutAccessDoesNotLoadProfiles()
    {
        _ = Mock.CreateClaim(Mock.CreateCharacter("with claim"), Mock.Player);
        characterInfoRepository = new FakeCharacterInfoRepository(Mock);
        IUnifiedGridClient service = CreateService(UgScopeView.Master, Mock.Player.UserId);

        (await service.GetGrid(Mock.ProjectInfo.ProjectId, UgScopeView.Master, new UgFilterView(UgStatusFilterView.Active, Problems: UgProblemFilterView.WithProblems), 1))
            .Items.ShouldBeEmpty();
    }

    #endregion

    #region Финансовые проблемы и «Игроку нужно заполнить» (#6087)

    private static void Pay(DataModel.Claim claim, int amount)
        => claim.FinanceOperations.Add(new FinanceOperation
        {
            MoneyAmount = amount,
            State = FinanceOperationState.Approved,
            OperationType = FinanceOperationType.Submit,
        });

    private async Task<IReadOnlyCollection<ClaimIdentification>> GetClaimIds(UgStatusFilterView status, UgProblemFilterView problems)
        => [.. (await GetItems(status, UgScopeView.Master, problems: problems)).SelectMany(item => item.Claims).Select(c => c.ClaimId.ShouldNotBeNull())];

    /// <summary>
    /// «Финансы» = старые «Неоплаченные принятые» + «Оплаченные отклонённые»: у
    /// принятой заявки долг, у неактивной (отклонённой, отозванной, в листе ожидания) — оплата.
    /// Заявка в обсуждении с оплатой сюда не попадает.
    /// </summary>
    [Fact]
    public async Task FinanceKeepsApprovedWithDebtAndInactivePaid()
    {
        var withDebt = Mock.CreateApprovedClaim(Mock.CreateCharacter("with debt"), Mock.Player);
        withDebt.CurrentFee = 1000;
        Pay(withDebt, 300);
        var paidInFull = Mock.CreateApprovedClaim(Mock.CreateCharacter("paid in full"), Mock.Player);
        paidInFull.CurrentFee = 1000;
        Pay(paidInFull, 1000);

        var shared = Mock.CreateCharacter("shared");
        var declinedPaid = Mock.CreateClaim(shared, Mock.Player);
        declinedPaid.ClaimStatus = ClaimStatus.DeclinedByMaster;
        Pay(declinedPaid, 500);
        var onHoldPaid = Mock.CreateClaim(shared, Mock.Master);
        onHoldPaid.ClaimStatus = ClaimStatus.OnHold;
        Pay(onHoldPaid, 500);
        var declinedUnpaid = Mock.CreateClaim(shared, Mock.Player);
        declinedUnpaid.ClaimStatus = ClaimStatus.DeclinedByUser;
        var discussedPaid = Mock.CreateClaim(shared, Mock.Master);
        Pay(discussedPaid, 500);

        (await GetClaimIds(UgStatusFilterView.All, UgProblemFilterView.Finance))
            .ShouldBe([withDebt.GetId(), declinedPaid.GetId(), onHoldPaid.GetId()], ignoreOrder: true);
    }

    /// <summary>
    /// Финансам не нужны ни профили игроков, ни валидатор: баланс считается по самой заявке. Профили
    /// грузятся уже только для показанной страницы.
    /// </summary>
    [Fact]
    public async Task FinanceDoesNotValidateWholeScope()
    {
        for (var i = 0; i < UnifiedGridViewService.PageSize + 5; i++)
        {
            var claim = Mock.CreateApprovedClaim(Mock.CreateCharacter($"character {i:D3}"), Mock.Player);
            claim.CurrentFee = 1000;
        }
        var validated = 0;
        problemsOf = _ =>
        {
            validated++;
            return [];
        };

        _ = await GetItems(UgStatusFilterView.Approved, UgScopeView.Master, problems: UgProblemFilterView.Finance);

        validated.ShouldBe(UnifiedGridViewService.PageSize);
    }

    /// <summary>
    /// «Игроку нужно заполнить» — проблемы, которые блокируют регистрацию и которые игрок исправит сам.
    /// Не в счёт: незаполненное поле,
    /// которое игрок не может редактировать (блокирует, но исправит только мастер), обычное
    /// предупреждение (регистрацию не блокирует) и подсказка по профилю (тоже не блокирует).
    /// </summary>
    [Fact]
    public async Task PlayerToFillKeepsClaimsPlayerCanFix()
    {
        var toFill = Mock.CreateClaim(Mock.CreateCharacter("to fill"), Mock.Player);
        var masterField = Mock.CreateClaim(Mock.CreateCharacter("master field"), Mock.Player);
        var notBlocking = Mock.CreateClaim(Mock.CreateCharacter("not blocking"), Mock.Player);
        var hintOnly = Mock.CreateClaim(Mock.CreateCharacter("hint only"), Mock.Player);
        ProblemsFor(
            (toFill, new ProfileRelatedProblem(ClaimProblemType.SensitiveDataNotAllowed, ProblemSeverity.Warning)),
            (masterField, new FieldRelatedProblem(ClaimProblemType.FieldIsEmpty, ProblemSeverity.Warning, Mock.MasterOnlyFieldInfo)),
            (notBlocking, Warning),
            (hintOnly, new ProfileRelatedProblem(ClaimProblemType.SensitiveDataNotAllowed, ProblemSeverity.Hint)));

        (await GetClaimIds(UgStatusFilterView.Active, UgProblemFilterView.PlayerToFill))
            .ShouldBe([toFill.GetId()]);
    }

    /// <summary>
    /// «Игроку нужно заполнить» не зовёт валидатор второй раз: отбор идёт по уже посчитанным
    /// проблемам, каждая заявка валидируется один раз.
    /// </summary>
    [Fact]
    public async Task PlayerToFillValidatesEachClaimOnce()
    {
        var claim = Mock.CreateClaim(Mock.CreateCharacter("to fill"), Mock.Player);
        var validated = new List<ClaimIdentification>();
        problemsOf = context =>
        {
            validated.Add(context.ClaimId);
            return [new ProfileRelatedProblem(ClaimProblemType.SensitiveDataNotAllowed, ProblemSeverity.Warning)];
        };

        _ = await GetItems(UgStatusFilterView.Active, UgScopeView.Master, problems: UgProblemFilterView.PlayerToFill);

        validated.ShouldBe([claim.GetId()]);
    }

    #endregion

    #region Группа и ответственный (ADR027 §2, шаг 4)

    private CharacterGroupIdentification GroupId => new(Mock.ProjectInfo.ProjectId, Mock.Group.CharacterGroupId);

    private DataModel.Character CreateCharacterInGroup(string name)
    {
        var character = Mock.CreateCharacter(name);
        character.ParentCharacterGroupIds = [Mock.Group.CharacterGroupId];
        return character;
    }

    /// <summary>Фильтр по группе берёт её вместе с подгруппами.</summary>
    [Fact]
    public async Task GroupFilterLimitsMasterToGroupWithSubgroups()
    {
        var inGroup = CreateCharacterInGroup("in group");
        var subgroup = Mock.CreateCharacterGroup();
        subgroup.ParentCharacterGroupIds = [Mock.Group.CharacterGroupId];
        Mock.ReInitProjectInfo();
        var inSubgroup = Mock.CreateCharacter("in subgroup");
        inSubgroup.ParentCharacterGroupIds = [subgroup.CharacterGroupId];

        (await GetPage(UgStatusFilterView.Active, UgScopeView.Master, group: GroupId)).Items
            .Select(item => item.Character.Name.Name)
            .ShouldBe([inGroup.CharacterName, inSubgroup.CharacterName], ignoreOrder: true);
    }

    [Fact]
    public async Task UnknownGroupGivesEmptyGrid()
        => (await GetPage(
            UgStatusFilterView.Active,
            UgScopeView.Master,
            group: new CharacterGroupIdentification(Mock.ProjectInfo.ProjectId, 99999)))
            .Items.ShouldBeEmpty();

    /// <summary>Фильтры объединяются через «И»: ответственный и проблемы вместе.</summary>
    [Fact]
    public async Task ResponsibleAndProblemsCombine()
    {
        var character = Mock.CreateCharacter("three claims");
        var mineWithProblem = Mock.CreateClaim(character, Mock.Player);
        _ = Mock.CreateClaim(character, Mock.Master);
        var otherWithProblem = Mock.CreateClaim(character, Mock.Master);
        otherWithProblem.ResponsibleMasterUserId = Mock.Player.UserId;
        ProblemsFor((mineWithProblem, Warning), (otherWithProblem, Warning));

        var item = (await GetPage(
            UgStatusFilterView.Active,
            UgScopeView.Master,
            problems: UgProblemFilterView.WithProblems,
            responsible: new UserIdentification(Mock.Master.UserId)))
            .Items.ShouldHaveSingleItem();

        item.Claims.Select(c => c.ClaimId).ShouldBe([mineWithProblem.GetId()]);
    }

    /// <summary>Группа чужого проекта не открывает чужих персонажей и не роняет грид.</summary>
    [Fact]
    public async Task GroupFromAnotherProjectGivesEmptyGrid()
        => (await GetPage(
            UgStatusFilterView.Active,
            UgScopeView.Master,
            group: new CharacterGroupIdentification(new ProjectIdentification(Mock.ProjectInfo.ProjectId.Value + 1), Mock.Group.CharacterGroupId)))
            .Items.ShouldBeEmpty();

    /// <summary>
    /// Фильтр по группе действует и капитану: у капитана с правилами на корень выбранная группа
    /// оставляет своих персонажей, а персонажей вне её прячет.
    /// </summary>
    [Fact]
    public async Task GroupFilterAppliesToCaptain()
    {
        Mock.Group.ParentCharacterGroupIds = [Mock.Project.CharacterGroups.Single(g => g.IsRoot).CharacterGroupId];
        Mock.ReInitProjectInfo();
        _ = CreateCharacterInGroup("in group");

        (await GetPage(UgStatusFilterView.Active, group: GroupId)).Items
            .Select(item => item.Character.Name.Name)
            .ShouldBe(["in group"], ignoreOrder: true);
    }

    /// <summary>Группа вне поддеревьев правил капитана пересечением пуста — грид пуст.</summary>
    [Fact]
    public async Task GroupFilterOutsideCaptainRulesGivesEmptyGrid()
    {
        // Персонаж есть и в группе правил капитана — без пересечения фильтр отдал бы его.
        _ = CreateCharacterInGroup("in captain group");

        (await GetPage(
            UgStatusFilterView.Active,
            captainRules: new FakeCaptainRulesRepository(Mock, groupId: Mock.Group.CharacterGroupId),
            group: new CharacterGroupIdentification(
                Mock.ProjectInfo.ProjectId,
                Mock.Project.CharacterGroups.Single(g => g.IsRoot).CharacterGroupId)))
            .Items.ShouldBeEmpty();
    }

    /// <summary>
    /// Фильтр по ответственному оставляет его заявки, а персонажи без них — в том числе вакансии —
    /// пропадают.
    /// </summary>
    [Fact]
    public async Task ResponsibleFilterKeepsClaimsOfThatMaster()
    {
        var character = Mock.CreateCharacter("two claims");
        var mine = Mock.CreateClaim(character, Mock.Player);
        var other = Mock.CreateClaim(character, Mock.Master);
        other.ResponsibleMasterUserId = Mock.Player.UserId;

        var item = (await GetPage(UgStatusFilterView.Active, UgScopeView.Master, responsible: new UserIdentification(Mock.Master.UserId)))
            .Items.ShouldHaveSingleItem();

        item.Claims.Select(c => c.ClaimId).ShouldBe([mine.GetId()]);
    }

    [Fact]
    public async Task ResponsibleFilterForCaptainThrows()
        => (await Should.ThrowAsync<InvalidOperationException>(
                () => GetPage(UgStatusFilterView.Active, responsible: new UserIdentification(Mock.Player.UserId))))
            .Message.ShouldContain("только в мастерском скоупе");

    /// <summary>
    /// Строка показывает те же группы, что сетка ролей: без корня и без удалённых.
    /// </summary>
    [Fact]
    public async Task RowShowsActiveGroupsWithoutRoot()
    {
        var character = Mock.CreateCharacter("two groups");
        character.ParentCharacterGroupIds = [Mock.Group.CharacterGroupId, Mock.Project.CharacterGroups.Single(g => g.IsRoot).CharacterGroupId];

        var item = (await GetItems(UgStatusFilterView.Active, UgScopeView.Master))
            .Single(x => x.Character.Name.Name == character.CharacterName);

        item.Character.Groups.Select(g => g.CharacterGroupId).ShouldBe([GroupId]);
    }

    [Fact]
    public async Task RowHidesDeletedGroup()
    {
        Mock.Group.IsActive = false;
        Mock.ReInitProjectInfo();
        var character = CreateCharacterInGroup("in deleted group");

        (await GetItems(UgStatusFilterView.Active, UgScopeView.Master))
            .Single(x => x.Character.Name.Name == character.CharacterName)
            .Character.Groups.ShouldBeEmpty();
    }

    /// <summary>Скрытую группу видит мастер, но не капитан.</summary>
    [Theory]
    [InlineData(UgScopeView.Master, true)]
    [InlineData(UgScopeView.Captain, false)]
    public async Task HiddenGroupOnlyForMaster(UgScopeView scope, bool visible)
    {
        Mock.Group.IsPublic = false;
        Mock.ReInitProjectInfo();
        var character = CreateCharacterInGroup("in hidden group");
        character.IsPublic = true;

        var item = (await GetItems(UgStatusFilterView.Active, scope, userId: scope == UgScopeView.Master ? null : Mock.Player.UserId,
            captainRules: new FakeCaptainRulesRepository(Mock, groupId: Mock.Group.CharacterGroupId)))
            .Single(x => x.Character.Name.Name == character.CharacterName);

        item.Character.Groups.Any().ShouldBe(visible);
    }

    #endregion

    #region Массовые операции и непрочитанные комментарии (ADR027 §4, §5, шаг 6)

    /// <summary>
    /// Идентификаторы для массовых операций — весь результат фильтра без пейджинга: заявки всех
    /// строк, а из персонажей — только те, у кого показанные заявки есть (вакансии — нет).
    /// </summary>
    [Fact]
    public async Task MasterPageCarriesOperationIdsOfWholeFilter()
    {
        var withClaims = Mock.CreateCharacter("with claims");
        var first = Mock.CreateClaim(withClaims, Mock.Player);
        var second = Mock.CreateClaim(withClaims, Mock.Master);
        _ = Mock.CreateCharacter("vacancy");

        var page = await GetPage(UgStatusFilterView.Active, UgScopeView.Master);

        page.OperationClaimIds.ShouldBe([first.GetId(), second.GetId()], ignoreOrder: true);
        page.OperationCharacterIds.ShouldBe([withClaims.GetId()]);
    }

    /// <summary>Идентификаторы следуют фильтру: отфильтрованные заявки в операции не попадают.</summary>
    [Fact]
    public async Task OperationIdsFollowResponsibleFilter()
    {
        var character = Mock.CreateCharacter("two claims");
        var mine = Mock.CreateClaim(character, Mock.Player);
        var other = Mock.CreateClaim(character, Mock.Master);
        other.ResponsibleMasterUserId = Mock.Player.UserId;

        var page = await GetPage(
            UgStatusFilterView.Active, UgScopeView.Master, responsible: new UserIdentification(Mock.Master.UserId));

        page.OperationClaimIds.ShouldBe([mine.GetId()]);
    }

    /// <summary>Капитану массовые операции недоступны — коллекции пустые (ADR027 §5).</summary>
    [Fact]
    public async Task CaptainGetsEmptyOperationIds()
    {
        _ = Mock.CreateClaim(Mock.CreateCharacter("with claim"), Mock.Player);

        var page = await GetPage(UgStatusFilterView.Active);

        page.OperationClaimIds.ShouldBeEmpty();
        page.OperationCharacterIds.ShouldBeEmpty();
    }

    /// <summary>
    /// Бейдж непрочитанных — по заявкам страницы и только в мастерском скоупе: у капитана его нет.
    /// </summary>
    [Fact]
    public async Task MasterClaimCarriesUnreadCommentsCount()
    {
        var character = Mock.CreateCharacter("with claim");
        var claim = Mock.CreateClaim(character, Mock.Player);
        claim.CommentDiscussionId = 4242;
        unread[new CommentDiscussionId(4242)] = 7;

        ClaimRow(await GetItems(UgStatusFilterView.Active, UgScopeView.Master), claim).UnreadCommentsCount.ShouldBe(7);
        ClaimRow(await GetItems(UgStatusFilterView.Active), claim).UnreadCommentsCount.ShouldBeNull();
    }

    #endregion

    #region Кем обновлена (ADR027 §4, issue #6092)

    /// <summary>Метка комментария: на день позже подачи (CreateDate ставится «сейчас»).</summary>
    private static DateTimeOffset CommentAt() => DateTimeOffset.UtcNow.AddDays(1);

    /// <summary>Подача заявки — последнее событие, автор — игрок: подпись «игроком».</summary>
    [Fact]
    public async Task SubmissionIsMarkedAsPlayer()
    {
        var claim = Mock.CreateClaim(Mock.CreateCharacter("submitted"), Mock.Player);

        var row = ClaimRow(await GetItems(UgStatusFilterView.Active, UgScopeView.Master), claim);

        row.LastModifiedBy.ShouldNotBeNull().DisplayName.ShouldBe("игроком");
    }

    /// <summary>
    /// Комментарий игрока после подачи — автор всё ещё игрок: подпись «игроком», а не ссылка
    /// на него (как в старом списке заявок).
    /// </summary>
    [Fact]
    public async Task PlayerCommentIsMarkedAsPlayer()
    {
        var claim = Mock.CreateClaim(Mock.CreateCharacter("player comment"), Mock.Player);
        claim.LastPlayerCommentAt = CommentAt();

        var row = ClaimRow(await GetItems(UgStatusFilterView.Active, UgScopeView.Master), claim);

        row.LastModifiedBy.ShouldNotBeNull().DisplayName.ShouldBe("игроком");
    }

    /// <summary>Мастерский комментарий другого мастера — подпись со ссылкой на него.</summary>
    [Fact]
    public async Task MasterCommentShowsMasterLink()
    {
        var anotherMaster = Mock.CreateMaster("Мастер Второй");
        Mock.ReInitProjectInfo();
        var claim = Mock.CreateClaim(Mock.CreateCharacter("master comment"), Mock.Player);
        claim.LastMasterCommentAt = CommentAt();
        claim.LastMasterCommentBy_Id = anotherMaster.UserId;

        var row = ClaimRow(await GetItems(UgStatusFilterView.Active, UgScopeView.Master), claim);

        var by = row.LastModifiedBy.ShouldNotBeNull();
        by.UserId.ShouldBe(new UserIdentification(anotherMaster.UserId));
        by.DisplayName.ShouldContain("Мастер Второй");
    }

    /// <summary>Комментарий текущего пользователя — подпись «мной».</summary>
    [Fact]
    public async Task OwnCommentIsMarkedAsMe()
    {
        var claim = Mock.CreateClaim(Mock.CreateCharacter("own comment"), Mock.Player);
        claim.LastMasterCommentAt = CommentAt();
        claim.LastMasterCommentBy_Id = Mock.Master.UserId;

        var row = ClaimRow(await GetItems(UgStatusFilterView.Active, UgScopeView.Master), claim);

        // Текущий пользователь теста — Mock.Master (FakeCurrentUserAccessor по умолчанию).
        row.LastModifiedBy.ShouldNotBeNull().DisplayName.ShouldBe("мной");
    }

    /// <summary>
    /// Автор-мастер, удалённый из ACL проекта, имени не получает: подписи нет совсем (null),
    /// а грид не падает.
    /// </summary>
    [Fact]
    public async Task MasterRemovedFromAclShowsNoAuthor()
    {
        var formerMaster = Mock.CreateMaster("Бывший мастер");
        var claim = Mock.CreateClaim(Mock.CreateCharacter("former master comment"), Mock.Player);
        claim.LastMasterCommentAt = CommentAt();
        claim.LastMasterCommentBy_Id = formerMaster.UserId;
        Mock.Project.ProjectAcls.Remove(Mock.Project.ProjectAcls.Single(acl => acl.UserId == formerMaster.UserId));
        Mock.ReInitProjectInfo();

        var row = ClaimRow(await GetItems(UgStatusFilterView.Active, UgScopeView.Master), claim);

        row.LastModifiedBy.ShouldBeNull();
    }

    /// <summary>Капитану автора не шлют: подпись «кем обновлена» — мастерский скоуп (ADR027 §4).</summary>
    [Fact]
    public async Task CaptainDoesNotGetLastModifiedBy()
    {
        var claim = Mock.CreateClaim(Mock.CreateCharacter("captain view"), Mock.Player);
        claim.LastPlayerCommentAt = CommentAt();

        ClaimRow(await GetItems(UgStatusFilterView.Active), claim).LastModifiedBy.ShouldBeNull();
    }

    #endregion

    #region Иконка редактирования персонажа

    /// <summary>Мастеру с правом CanEditRoles грид даёт иконку редактирования — как сетка ролей.</summary>
    [Fact]
    public async Task MasterWithEditRolesRightGetsCanEdit()
    {
        var item = (await GetItems(UgStatusFilterView.Active, UgScopeView.Master))
            .Single(x => x.Character.Name.Name == Mock.Character.CharacterName);

        item.Character.CanEdit.ShouldBeTrue();
    }

    /// <summary>Мастеру без права CanEditRoles иконки редактирования нет.</summary>
    [Fact]
    public async Task MasterWithoutEditRolesRightGetsNoCanEdit()
    {
        var master = Mock.CreateMaster();
        Mock.Project.ProjectAcls.Single(acl => acl.UserId == master.UserId).CanEditRoles = false;
        Mock.ReInitProjectInfo();

        var item = (await GetItems(UgStatusFilterView.Active, UgScopeView.Master, userId: master.UserId))
            .Single(x => x.Character.Name.Name == Mock.Character.CharacterName);

        item.Character.CanEdit.ShouldBeFalse();
    }

    /// <summary>
    /// Капитанский скоуп иконки редактирования не даёт — даже если капитан зашёл мастером:
    /// редактирование ролей даёт только мастерский скоуп (зеркально сетке ролей).
    /// </summary>
    [Fact]
    public async Task CaptainGetsNoCanEdit()
    {
        var item = (await GetItems(UgStatusFilterView.Active))
            .Single(x => x.Character.Name.Name == Mock.Character.CharacterName);

        item.Character.CanEdit.ShouldBeFalse();
    }

    #endregion

    #region Выгрузка (ADR027 §5, ревью #6025)

    private async Task<IReadOnlyList<ClaimInfo>> GetExport(
        UgStatusFilterView filter = UgStatusFilterView.Active,
        UgProblemFilterView problems = UgProblemFilterView.None,
        UserIdentification? responsible = null,
        int? userId = null,
        FakeUserRepository? userRepository = null)
    {
        characterInfoRepository = new FakeCharacterInfoRepository(Mock);
        IUnifiedGridExportSource service = CreateService(UgScopeView.Master, userId, userRepository: userRepository);

        return await service.GetClaimInfosForExport(
            Mock.ProjectInfo.ProjectId, new UgFilterView(filter, problems, Responsible: responsible));
    }

    /// <summary>
    /// Выгрузка получает <see cref="ClaimInfo"/> всего результата фильтра — без пейджинга и вторым
    /// походом в репозиторий за агрегатами: персонаж и профиль игрока приезжают вместе с заявкой.
    /// </summary>
    [Fact]
    public async Task ExportReturnsClaimInfosOfWholeFilter()
    {
        var character = Mock.CreateCharacter("two claims");
        var mine = Mock.CreateClaim(character, Mock.Player);
        var other = Mock.CreateClaim(character, Mock.Master);
        other.ResponsibleMasterUserId = Mock.Player.UserId;
        _ = Mock.CreateCharacter("vacancy");

        var claims = await GetExport(UgStatusFilterView.Active, responsible: new UserIdentification(Mock.Master.UserId));

        var info = claims.ShouldHaveSingleItem();
        info.ClaimId.ShouldBe(mine.GetId());
        info.Character.Id.ShouldBe(character.GetId());
        info.Player.UserId.ShouldBe(new UserIdentification(Mock.Player.UserId));
    }

    /// <summary>
    /// Профили игроков грузятся одним запросом на весь фильтр и только один раз: ClaimInfo собираются
    /// из уже загруженного, без повторной загрузки.
    /// </summary>
    [Fact]
    public async Task ExportLoadsPlayerProfilesOnce()
    {
        _ = Mock.CreateClaim(Mock.CreateCharacter("of player"), Mock.Player);
        _ = Mock.CreateClaim(Mock.CreateCharacter("of master"), Mock.Master);
        var userRepository = new FakeUserRepository(Mock);

        _ = await GetExport(userRepository: userRepository);

        userRepository.CallCount.ShouldBe(1);
    }

    /// <summary>
    /// С фильтром по проблемам конвейер уже загрузил профили для валидации всего результата — выгрузка
    /// переиспользует их, а не грузит заново.
    /// </summary>
    [Fact]
    public async Task ExportWithProblemFilterReusesProfilesLoadedByFilter()
    {
        var withProblem = Mock.CreateClaim(Mock.CreateCharacter("with problem"), Mock.Player);
        ProblemsFor((withProblem, Warning));
        var userRepository = new FakeUserRepository(Mock);

        var claims = await GetExport(problems: UgProblemFilterView.WithProblems, userRepository: userRepository);

        claims.Select(c => c.ClaimId).ShouldBe([withProblem.GetId()]);
        userRepository.CallCount.ShouldBe(1);
    }

    /// <summary>Мастерский скоуп выгрузки проверяет права, как и страница: без них список пуст.</summary>
    [Fact]
    public async Task ExportRequiresMasterAccess()
    {
        _ = Mock.CreateClaim(Mock.CreateCharacter("with claim"), Mock.Player);

        (await GetExport(userId: Mock.Player.UserId, userRepository: FakeUserRepository.MustNotBeCalled("без доступа мастера профили не нужны")))
            .ShouldBeEmpty();
    }

    #endregion

    #region Фейки

    /// <summary>
    /// Гриду из репозитория заявок нужен только счётчик непрочитанного (ADR027 §4); капитан его не
    /// спрашивает вовсе. Остальное — не поддерживается, чтобы случайный вызов упал, а не прошёл молча.
    /// </summary>
    private sealed class FakeUnreadRepository(Dictionary<CommentDiscussionId, int> unread, bool mayBeAsked) : IClaimsRepository
    {
        public Task<Dictionary<CommentDiscussionId, int>> GetUnreadDiscussionsForClaims(
            IReadOnlyCollection<ClaimIdentification> claimIds, UserIdentification userId, bool hasMasterAccess)
            => mayBeAsked
                ? Task.FromResult(unread)
                : throw new InvalidOperationException("капитан непрочитанные комментарии не видит");

        public void Dispose() { }

        public Task<IReadOnlyCollection<Claim>> GetClaims(int projectId, ClaimStatusSpec status) => throw new NotSupportedException();
        public Task<IReadOnlyCollection<Claim>> GetClaimsForPlayer(UserIdentification userId, ClaimStatusSpec status) => throw new NotSupportedException();
        public Task<IReadOnlyCollection<MyClaimShortInfo>> GetMyActiveClaimsInActiveProjects(UserIdentification userId) => throw new NotSupportedException();
        public Task<IReadOnlyCollection<Claim>> GetClaimsForPlayer(ProjectIdentification projectId, UserIdentification userId, ClaimStatusSpec status) => throw new NotSupportedException();
        public Task<bool> HasRecentPlayerClaimOnCharacter(CharacterIdentification characterId, UserIdentification playerId, DateTime createdAfter) => throw new NotSupportedException();
        public Task<IReadOnlyCollection<ClaimWithPlayer>> GetClaimHeadersWithPlayer(IReadOnlyCollection<ClaimIdentification> claimIds) => throw new NotSupportedException();
        public Task<IReadOnlyCollection<Claim>> GetClaimsForMaster(int projectId, int userId, ClaimStatusSpec status) => throw new NotSupportedException();
        public Task<Claim?> GetClaim(ClaimIdentification claimId) => throw new NotSupportedException();
        public Task<Claim?> GetClaimWithDetails(ClaimIdentification claimId) => throw new NotSupportedException();
        public Task<IReadOnlyCollection<ClaimWithPlayer>> GetClaimHeadersWithPlayer(IReadOnlyCollection<CharacterGroupIdentification> characterGroupsIds, ClaimStatusSpec spec) => throw new NotSupportedException();
        public Task<IReadOnlyCollection<ClaimWithPlayer>> GetClaimsHeadersForPlayer(ProjectIdentification projectId, ClaimStatusSpec claimStatusSpec, UserIdentification userId) => throw new NotSupportedException();
        public Task<IReadOnlyCollection<ClaimCountByMaster>> GetClaimsCountByMasters(int projectId, ClaimStatusSpec claimStatusSpec) => throw new NotSupportedException();
        public Task<IReadOnlyCollection<ClaimWithPlayer>> GetClaimHeadersWithPlayer(ProjectIdentification projectId, ClaimStatusSpec approved) => throw new NotSupportedException();
        public Task<IReadOnlyCollection<Claim>> GetClaimsForRoomType(int projectId, ClaimStatusSpec claimStatusSpec, int? roomTypeId) => throw new NotSupportedException();
        public Task<IReadOnlyCollection<ClaimSearchEntry>> GetClaimsForSearch(ProjectIdentification projectId, ClaimStatusSpec claimStatusSpec, UserIdentification? responsibleMasterId) => throw new NotSupportedException();
        public Task<IReadOnlyCollection<ClaimWithPlayer>> GetApprovedClaimHeadersWithoutAccommodation(ProjectIdentification projectId) => throw new NotSupportedException();
        public Task<IReadOnlyCollection<ClaimIdentification>> GetActiveClaimIdsWithoutAccommodation(ProjectIdentification projectId) => throw new NotSupportedException();
        public Task<Dictionary<CommentDiscussionId, int>> GetUnreadDiscussionsForClaims(int projectId, ClaimStatusSpec claimStatusSpec, int userId, bool hasMasterAccess) => throw new NotSupportedException();
        public Task<Dictionary<CommentDiscussionId, int>> GetUnreadDiscussionsForPlayerClaims(UserIdentification playerId, UserIdentification viewerId) => throw new NotSupportedException();
        public Task<IReadOnlyCollection<PlayerClaimId>> GetClaimIdsForPlayers(ProjectIdentification projectId, IReadOnlyCollection<UserIdentification> userIds) => throw new NotSupportedException();
        public Task<IReadOnlyCollection<CommentClaimId>> GetClaimIdsByCommentIds(IReadOnlyCollection<int> commentIds) => throw new NotSupportedException();
    }

    private sealed class FuncProblemValidator(Func<ClaimInfo, IEnumerable<ClaimProblem>> problems) : IClaimProblemValidator
    {
        public IEnumerable<ClaimProblem> Validate(ClaimInfo context, ProblemSeverity minimalSeverity = ProblemSeverity.Hint)
            => problems(context).Where(problem => problem.Severity >= minimalSeverity);

        public IEnumerable<FieldRelatedProblem> ValidateFieldsOnly(ClaimInfo context) => throw new NotSupportedException();

        public IEnumerable<FieldRelatedProblem> ValidateFieldsOnly(ClaimInfo context, IEnumerable<ProjectFieldIdentification> fields)
            => throw new NotSupportedException();
    }

    #endregion

    private sealed class FakeCaptainRulesRepository(MockedProject mock, bool hasRules = true, int? groupId = null) : ICaptainRulesRepository
    {
        public Task<IReadOnlyCollection<CaptainAccessRule>> GetCaptainRules(ProjectIdentification projectIdentification)
            => throw new NotImplementedException();

        public Task<IReadOnlyCollection<CaptainAccessRule>> GetCaptainRules(ProjectIdentification projectIdentification, UserIdentification userId)
            => Task.FromResult<IReadOnlyCollection<CaptainAccessRule>>(
                hasRules
                    ? [new CaptainAccessRule(
                        new CharacterGroupIdentification(projectIdentification, groupId ?? mock.Project.CharacterGroups.Single(g => g.IsRoot).CharacterGroupId),
                        userId,
                        CanApprove: true)]
                    : []);
    }
}
