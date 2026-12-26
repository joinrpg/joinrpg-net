using JoinRpg.DataModel;
using JoinRpg.DataModel.Mocks;
using JoinRpg.Domain;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.WebPortal.Managers.Claims;
using JoinRpg.XGameApi.Contract;

namespace JoinRpg.WebPortal.Managers.Test.Claims;

/// <summary>
/// <see cref="ClaimApiViewService"/> — общий слой заявок для x-game-api и MCP (ADR012).
/// </summary>
public class ClaimApiViewServiceTests
{
    private readonly MockedProject mock = new();

    private ClaimApiViewService CreateService(int? userId = null)
    {
        var claimsRepository = new FakeClaimsRepository(mock);
        claimsRepository.Headers.AddRange(mock.Project.Claims.Select(FakeClaimsRepository.ToHeader));
        return new(
            claimsRepository,
            new FakeClaimInfoRepository(mock),
            new FakeProjectMetadataRepository(mock),
            new FakeCurrentUserAccessor(userId ?? mock.Master.UserId));
    }

    private ProjectIdentification ProjectId => mock.ProjectInfo.ProjectId;

    private Claim CreateClaim(ClaimStatus status, string characterName = "Персонаж", User? player = null)
    {
        var character = mock.CreateCharacter(characterName);
        if (status is ClaimStatus.Approved)
        {
            return mock.CreateApprovedClaim(character, player ?? mock.Player);
        }
        if (status is ClaimStatus.CheckedIn)
        {
            return mock.CreateCheckedInClaim(character, player ?? mock.Player);
        }
        var claim = mock.CreateClaim(character, player ?? mock.Player);
        claim.ClaimStatus = status;
        return claim;
    }

    private async Task<int[]> Search(ClaimSearchFilter filter)
    {
        var result = await CreateService().SearchClaims(ProjectId, filter);
        result.TotalCount.ShouldBe(result.Claims.Length);
        return [.. result.Claims.Select(claim => claim.ClaimId)];
    }

    [Theory]
    [InlineData(ClaimStatusFilterEnum.Any, new[]
    {
        ClaimStatus.AddedByUser, ClaimStatus.AddedByMaster, ClaimStatus.Discussed, ClaimStatus.Approved,
        ClaimStatus.CheckedIn, ClaimStatus.OnHold, ClaimStatus.DeclinedByMaster, ClaimStatus.DeclinedByUser,
    })]
    [InlineData(ClaimStatusFilterEnum.Active, new[]
    {
        ClaimStatus.AddedByUser, ClaimStatus.AddedByMaster, ClaimStatus.Discussed, ClaimStatus.Approved, ClaimStatus.CheckedIn,
    })]
    [InlineData(ClaimStatusFilterEnum.Discussion, new[] { ClaimStatus.AddedByUser, ClaimStatus.AddedByMaster, ClaimStatus.Discussed })]
    [InlineData(ClaimStatusFilterEnum.Approved, new[] { ClaimStatus.Approved, ClaimStatus.CheckedIn })]
    [InlineData(ClaimStatusFilterEnum.OnHold, new[] { ClaimStatus.OnHold })]
    [InlineData(ClaimStatusFilterEnum.Declined, new[] { ClaimStatus.DeclinedByMaster, ClaimStatus.DeclinedByUser })]
    public async Task SearchClaims_ByStatus(ClaimStatusFilterEnum filter, ClaimStatus[] expected)
    {
        var claims = Enum.GetValues<ClaimStatus>().ToDictionary(status => status, status => CreateClaim(status).ClaimId);

        (await Search(new ClaimSearchFilter(Status: filter)))
            .ShouldBe(expected.Select(status => claims[status]), ignoreOrder: true);
    }

    [Fact]
    public async Task SearchClaims_NoFilters_ReturnsAllStatuses()
    {
        foreach (var status in Enum.GetValues<ClaimStatus>())
        {
            _ = CreateClaim(status);
        }

        var result = await CreateService().SearchClaims(ProjectId, new ClaimSearchFilter());

        result.Claims.Select(claim => claim.Status).ShouldBe(Enum.GetValues<ClaimStatusEnum>(), ignoreOrder: true);
    }

    [Fact]
    public async Task SearchClaims_FillsRow()
    {
        var claim = CreateClaim(ClaimStatus.DeclinedByMaster, "Граф");
        claim.CreateDate = new DateTime(2026, 1, 2);
        claim.LastUpdateDateTime = new DateTime(2026, 3, 4);
        claim.CommentDiscussionId = 777;

        var row = (await CreateService().SearchClaims(ProjectId, new ClaimSearchFilter())).Claims.ShouldHaveSingleItem();

        row.ClaimId.ShouldBe(claim.ClaimId);
        row.CharacterId.ShouldBe(claim.CharacterId);
        row.CharacterName.ShouldBe("Граф");
        row.PlayerUserId.ShouldBe(mock.Player.UserId);
        row.PlayerDisplayName.ShouldBe("Player");
        row.Status.ShouldBe(ClaimStatusEnum.DeclinedByMaster);
        row.ResponsibleMasterUserId.ShouldBe(mock.Master.UserId);
        row.CreatedAt.ShouldBe(new DateTime(2026, 1, 2));
        row.UpdatedAt.ShouldBe(new DateTime(2026, 3, 4));
        row.CommentDiscussionId.ShouldBe(777);
    }

    [Theory]
    [InlineData("граф")]
    [InlineData(" ГРАФ ")]
    [InlineData("{0}")]
    [InlineData("заявка{0}")]
    [InlineData("%Заявка{0}")]
    public async Task SearchClaims_ByTextOrId(string query)
    {
        var claim = CreateClaim(ClaimStatus.Discussed, "Старый Граф");
        _ = CreateClaim(ClaimStatus.Discussed, "Барон");

        (await Search(new ClaimSearchFilter(string.Format(query, claim.ClaimId)))).ShouldBe([claim.ClaimId]);
    }

    [Theory]
    [InlineData("вася", true)]
    [InlineData("василиск", true)]
    // ФИО и email — персональные данные, по ним искать нельзя (#6664).
    [InlineData("Секретов", false)]
    [InlineData("Василий", false)]
    [InlineData("secret-mail", false)]
    [InlineData("example.com", false)]
    public async Task SearchClaims_ByPlayer_OnlyDisplayNameAndNicknames(string query, bool found)
    {
        var claim = CreateClaim(ClaimStatus.Discussed, player: new User
        {
            UserId = 100,
            PrefferedName = "Вася",
            BornName = "Василий",
            SurName = "Секретов",
            Email = "secret-mail@example.com",
            Extra = new UserExtra { Nicknames = "Василиск, Змей" },
            Claims = new HashSet<Claim>(),
        });

        (await Search(new ClaimSearchFilter(query))).ShouldBe(found ? [claim.ClaimId] : []);
    }

    [Fact]
    public async Task SearchClaims_ByGroup_IncludesSubgroupsAndComparesIdsExactly()
    {
        // Группы 1 и 2 — уже в моке. Доходим до группы 2x: её id содержит «2» подстрокой.
        var parent = mock.Group;
        parent.ParentCharacterGroupIds = [mock.Project.CharacterGroups.Single(group => group.IsRoot).CharacterGroupId];
        CharacterGroup similar;
        do
        {
            similar = mock.CreateCharacterGroup();
            similar.ParentCharacterGroupIds = parent.ParentCharacterGroupIds;
        } while (similar.CharacterGroupId < 20);
        similar.CharacterGroupId.ToString().ShouldContain(parent.CharacterGroupId.ToString());
        var child = mock.CreateCharacterGroup();
        child.ParentCharacterGroupIds = [parent.CharacterGroupId];
        mock.ReInitProjectInfo();

        var inParent = CreateClaimInGroup(parent);
        var inChild = CreateClaimInGroup(child);
        var inSimilar = CreateClaimInGroup(similar);

        (await Search(new ClaimSearchFilter(CharacterGroupId: new(ProjectId, parent.CharacterGroupId))))
            .ShouldBe([inParent, inChild], ignoreOrder: true);
        (await Search(new ClaimSearchFilter(CharacterGroupId: new(ProjectId, similar.CharacterGroupId)))).ShouldBe([inSimilar]);

        int CreateClaimInGroup(CharacterGroup group)
        {
            var claim = CreateClaim(ClaimStatus.Discussed);
            claim.Character.ParentCharacterGroupIds = [group.CharacterGroupId];
            return claim.ClaimId;
        }
    }

    [Fact]
    public async Task SearchClaims_UnknownGroup_Throws()
        => await Should.ThrowAsync<JoinRpgEntityNotFoundException>(
            () => CreateService().SearchClaims(ProjectId, new ClaimSearchFilter(CharacterGroupId: new(ProjectId, 9999))));

    [Fact]
    public async Task SearchClaims_ByResponsibleMaster()
    {
        var other = mock.CreateMaster();
        _ = CreateClaim(ClaimStatus.Discussed);
        var claim = CreateClaim(ClaimStatus.Discussed);
        claim.ResponsibleMasterUserId = other.UserId;

        (await Search(new ClaimSearchFilter(ResponsibleMasterUserId: new(other.UserId)))).ShouldBe([claim.ClaimId]);
    }

    [Fact]
    public async Task SearchClaims_FiltersNarrowEachOther()
    {
        var claim = CreateClaim(ClaimStatus.DeclinedByUser, "Граф");
        _ = CreateClaim(ClaimStatus.Discussed, "Граф");
        _ = CreateClaim(ClaimStatus.DeclinedByUser, "Барон");

        (await Search(new ClaimSearchFilter("граф", ClaimStatusFilterEnum.Declined))).ShouldBe([claim.ClaimId]);
    }

    [Fact]
    public async Task SearchClaims_MoreThanLimit_ReturnsFreshestAndFullCount()
    {
        const int extra = 3;
        var start = new DateTime(2026, 1, 1);
        var claims = Enumerable.Range(0, IClaimApiViewService.MaxSearchResults + extra).Select(index =>
        {
            var claim = CreateClaim(ClaimStatus.Discussed);
            // По две заявки на одну дату: порядок внутри даты держит id.
            claim.LastUpdateDateTime = start.AddDays(index / 2);
            return claim;
        }).ToArray();

        var result = await CreateService().SearchClaims(ProjectId, new ClaimSearchFilter());

        result.TotalCount.ShouldBe(claims.Length);
        result.Claims.Select(claim => claim.ClaimId).ShouldBe(claims
            .OrderByDescending(claim => claim.LastUpdateDateTime)
            .ThenBy(claim => claim.ClaimId)
            .Take(IClaimApiViewService.MaxSearchResults)
            .Select(claim => claim.ClaimId));
    }

    [Fact]
    public async Task NonMaster_IsRefusedByEveryMethod()
    {
        var claim = CreateClaim(ClaimStatus.Discussed);
        // Автор заявки — игрок, а не мастер: этот слой только для мастеров.
        var service = CreateService(mock.Player.UserId);

        await Should.ThrowAsync<NoAccessToProjectException>(() => service.SearchClaims(ProjectId, new ClaimSearchFilter()));
        await Should.ThrowAsync<NoAccessToProjectException>(() => service.GetClaimsByIds(ProjectId, [claim.ClaimId]));
        await Should.ThrowAsync<NoAccessToProjectException>(() => service.GetClaimOrDefault(claim.GetId()));
    }

    [Fact]
    public async Task GetClaimsByIds_SkipsUnknownAndKeepsRequestedOrder()
    {
        var first = CreateClaim(ClaimStatus.Discussed);
        var second = CreateClaim(ClaimStatus.DeclinedByMaster);

        var result = await CreateService().GetClaimsByIds(ProjectId, [second.ClaimId, 9999, first.ClaimId, second.ClaimId]);

        result.Select(claim => claim.ClaimId).ShouldBe([second.ClaimId, first.ClaimId]);
    }

    [Fact]
    public async Task GetClaimOrDefault_UnknownClaim_ReturnsNull()
        => (await CreateService().GetClaimOrDefault(new ClaimIdentification(ProjectId, 9999))).ShouldBeNull();

    [Fact]
    public async Task GetClaimsByIds_DeclinedClaim_FillsDetails()
    {
        var claim = CreateClaim(ClaimStatus.DeclinedByMaster, "Граф");
        claim.ClaimDenialStatus = ClaimDenialReason.NotRespond;
        claim.CommentDiscussionId = 777;
        claim.CreateDate = new DateTime(2026, 1, 1);
        claim.LastUpdateDateTime = new DateTime(2026, 1, 2);
        claim.MasterAcceptedDate = new DateTime(2026, 1, 3);
        claim.MasterDeclinedDate = new DateTime(2026, 1, 4);
        claim.PlayerDeclinedDate = new DateTime(2026, 1, 5);
        claim.CheckInDate = new DateTime(2026, 1, 6);
        claim.CurrentFee = 1000;
        claim.FinanceOperations.Add(new FinanceOperation { MoneyAmount = 300, State = DomainTypes.Characters.Claims.Finances.FinanceOperationState.Approved });

        var result = (await CreateService().GetClaimsByIds(ProjectId, [claim.ClaimId])).ShouldHaveSingleItem();

        result.CharacterId.ShouldBe(claim.CharacterId);
        result.CharacterName.ShouldBe("Граф");
        result.PlayerUserId.ShouldBe(mock.Player.UserId);
        result.PlayerDisplayName.ShouldBe("Player");
        result.PlayerContacts.Email.ShouldBe(mock.Player.Email);
        result.Status.ShouldBe(ClaimStatusEnum.DeclinedByMaster);
        result.DenialReason.ShouldBe(ClaimDenialReasonEnum.NotRespond);
        result.ResponsibleMasterUserId.ShouldBe(mock.Master.UserId);
        result.CommentDiscussionId.ShouldBe(777);
        result.CreatedAt.ShouldBe(new DateTime(2026, 1, 1));
        result.UpdatedAt.ShouldBe(new DateTime(2026, 1, 2));
        result.MasterAcceptedAt.ShouldBe(new DateTime(2026, 1, 3));
        result.MasterDeclinedAt.ShouldBe(new DateTime(2026, 1, 4));
        result.PlayerDeclinedAt.ShouldBe(new DateTime(2026, 1, 5));
        result.CheckedInAt.ShouldBe(new DateTime(2026, 1, 6));
        result.FeePaid.ShouldBe(300);
        result.FeeDue.ShouldBe(700);
        result.PaidInFull.ShouldBeFalse();
    }

    /// <summary>
    /// Поля — глазами самой заявки, как на её странице: слой заявки поверх слоя персонажа, причём
    /// у непринятой заявки из персонажа видны только публичные поля.
    /// </summary>
    [Theory]
    [InlineData(ClaimStatus.Discussed, false)]
    [InlineData(ClaimStatus.Approved, true)]
    public async Task GetClaimOrDefault_FieldsAreThoseOfTheClaim(ClaimStatus status, bool seesHiddenCharacterFields)
    {
        var claim = CreateClaim(status);
        MockedProject.AssignFieldValues(claim.Character,
            new FieldWithValue(mock.PublicFieldInfo, "публичное"),
            new FieldWithValue(mock.CharacterFieldInfo, "из персонажа"),
            new FieldWithValue(mock.MasterOnlyFieldInfo, "мастерское"));
        MockedProject.AssignFieldValues(claim, new FieldWithValue(mock.CharacterFieldInfo, "из заявки"));

        var result = (await CreateService().GetClaimOrDefault(claim.GetId())).ShouldNotBeNull();

        var values = result.Fields.ToDictionary(field => field.ProjectFieldId, field => field.Value);
        values[mock.PublicFieldInfo.Id.ProjectFieldId].ShouldBe("публичное");
        values[mock.CharacterFieldInfo.Id.ProjectFieldId].ShouldBe("из заявки");
        values.ContainsKey(mock.MasterOnlyFieldInfo.Id.ProjectFieldId).ShouldBe(seesHiddenCharacterFields);
    }
}
