using System.Text.Json;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DomainTypes;
using JoinRpg.WebPortal.Managers.Claims;
using JoinRpg.XGameApi.Contract;
using ModelContextProtocol;

namespace JoinRpg.Mcp.Test;

public class ClaimMcpToolsTests
{
    [Fact]
    public async Task GetClaims_DropsContactsAndKeepsTheRest()
    {
        var result = await CreateTools(CreateClaim(10)).GetClaims(1, [10]);

        var claim = result.ShouldHaveSingleItem();
        claim.ClaimId.ShouldBe(10);
        claim.CharacterId.ShouldBe(20);
        claim.CharacterName.ShouldBe("Character");
        claim.PlayerUserId.ShouldBe(30);
        claim.PlayerDisplayName.ShouldBe("Nick");
        claim.Status.ShouldBe(ClaimStatusEnum.DeclinedByMaster);
        claim.DenialReason.ShouldBe(ClaimDenialReasonEnum.NotRespond);
        claim.ResponsibleMasterUserId.ShouldBe(40);
        claim.CommentDiscussionId.ShouldBe(50);
        claim.CreatedAt.ShouldBe(new DateTime(2026, 1, 1));
        claim.UpdatedAt.ShouldBe(new DateTime(2026, 1, 2));
        claim.MasterAcceptedAt.ShouldBe(new DateTime(2026, 1, 3));
        claim.MasterDeclinedAt.ShouldBe(new DateTime(2026, 1, 4));
        claim.PlayerDeclinedAt.ShouldBe(new DateTime(2026, 1, 5));
        claim.CheckedInAt.ShouldBe(new DateTime(2026, 1, 6));
        claim.Fields.ShouldHaveSingleItem().Value.ShouldBe("FieldValue");
        claim.FeePaid.ShouldBe(300);
        claim.FeeDue.ShouldBe(700);
        claim.PaidInFull.ShouldBeFalse();

        var json = JsonSerializer.Serialize(result, McpJsonUtilities.DefaultOptions);
        foreach (var secret in new[] { "secret@example.com", "SecretPhone", "SecretVk", "SecretTelegram", "987654321" })
        {
            json.ShouldNotContain(secret);
        }
    }

    /// <summary>В MCP enum'ы уходят строками: число модели ничего не говорит.</summary>
    [Fact]
    public async Task GetClaims_EnumsAreStrings()
    {
        var result = await CreateTools(CreateClaim(10)).GetClaims(1, [10]);

        var claim = JsonSerializer.SerializeToElement(result, McpJsonUtilities.DefaultOptions)[0];
        claim.GetProperty("status").GetString().ShouldBe("DeclinedByMaster");
        claim.GetProperty("denialReason").GetString().ShouldBe("NotRespond");
    }

    [Fact]
    public async Task GetClaims_EmptyList_Throws()
        => (await Should.ThrowAsync<McpException>(() => CreateTools().GetClaims(1, []))).Message.ShouldContain("claimIds");

    [Fact]
    public async Task GetClaims_TooManyIds_Throws()
    {
        List<int> atLimit = [.. Enumerable.Range(1, ClaimMcpTools.MaxClaimsPerCall)];
        var tools = CreateTools([.. atLimit.Select(CreateClaim)]);

        (await tools.GetClaims(1, atLimit)).Count.ShouldBe(ClaimMcpTools.MaxClaimsPerCall);
        _ = await Should.ThrowAsync<McpException>(() => tools.GetClaims(1, [.. atLimit, 1000]));
    }

    [Fact]
    public async Task GetClaims_UnknownIds_ThrowsAndListsThem()
    {
        var error = await Should.ThrowAsync<McpException>(() => CreateTools(CreateClaim(10)).GetClaims(1, [10, 777, 888]));

        error.Message.ShouldContain("777, 888");
        error.Message.ShouldNotContain("10,");
    }

    [Fact]
    public async Task SearchClaims_PassesFilters()
    {
        var service = new FakeClaimApiViewService([]);
        var tools = new ClaimMcpTools(service, McpPersonalDataTests.CreateAuthContext("1"));

        _ = await tools.SearchClaims(1);
        service.LastFilter.ShouldBe(new ClaimSearchFilter());

        _ = await tools.SearchClaims(1, "граф", ClaimStatusFilterEnum.Declined, 2, 3);
        service.LastFilter.ShouldBe(new ClaimSearchFilter(
            "граф",
            ClaimStatusFilterEnum.Declined,
            new CharacterGroupIdentification(new ProjectIdentification(1), 2),
            new UserIdentification(3)));
    }

    [Fact]
    public async Task SearchClaims_UnknownGroup_ThrowsClearError()
        => (await Should.ThrowAsync<McpException>(() => CreateTools().SearchClaims(1, characterGroupId: FakeClaimApiViewService.UnknownGroupId)))
            .Message.ShouldContain(FakeClaimApiViewService.UnknownGroupId.ToString());

    /// <summary>Фейк отвечает на любой проект, поэтому отказ — именно от проверки согласия.</summary>
    [Fact]
    public async Task ProjectNotGranted_EveryToolThrows()
    {
        var tools = CreateTools(CreateClaim(10));

        (await Should.ThrowAsync<McpException>(() => tools.SearchClaims(2))).Message.ShouldContain("не предоставлен");
        (await Should.ThrowAsync<McpException>(() => tools.GetClaims(2, [10]))).Message.ShouldContain("не предоставлен");
    }

    private static ClaimMcpTools CreateTools(params ClaimDetails[] claims)
        => new(new FakeClaimApiViewService(claims), McpPersonalDataTests.CreateAuthContext("1"));

    private static ClaimDetails CreateClaim(int claimId) => new(
        claimId,
        CharacterId: 20,
        new PlayerContacts("secret@example.com", "SecretPhone", "SecretVk", "SecretTelegram", 987654321),
        ClaimStatusEnum.DeclinedByMaster)
    {
        CharacterName = "Character",
        PlayerUserId = 30,
        PlayerDisplayName = "Nick",
        ResponsibleMasterUserId = 40,
        CommentDiscussionId = 50,
        DenialReason = ClaimDenialReasonEnum.NotRespond,
        CreatedAt = new DateTime(2026, 1, 1),
        UpdatedAt = new DateTime(2026, 1, 2),
        MasterAcceptedAt = new DateTime(2026, 1, 3),
        MasterDeclinedAt = new DateTime(2026, 1, 4),
        PlayerDeclinedAt = new DateTime(2026, 1, 5),
        CheckedInAt = new DateTime(2026, 1, 6),
        Fields = [new FieldValue { ProjectFieldId = 60, Value = "FieldValue", DisplayString = "FieldValue" }],
        FeePaid = 300,
        FeeDue = 700,
        PaidInFull = false,
    };

    private sealed class FakeClaimApiViewService(ClaimDetails[] claims) : IClaimApiViewService
    {
        public const int UnknownGroupId = 404;

        public ClaimSearchFilter? LastFilter { get; private set; }

        public Task<ClaimSearchResult> SearchClaims(ProjectIdentification projectId, ClaimSearchFilter filter)
        {
            LastFilter = filter;
            return filter.CharacterGroupId?.CharacterGroupId == UnknownGroupId
                ? throw new JoinRpgEntityNotFoundException(UnknownGroupId, "CharacterGroup")
                : Task.FromResult(new ClaimSearchResult { TotalCount = 0, Claims = [] });
        }

        public Task<IReadOnlyCollection<ClaimDetails>> GetClaimsByIds(ProjectIdentification projectId, IReadOnlyCollection<int> claimIds)
            => Task.FromResult<IReadOnlyCollection<ClaimDetails>>([.. claims.Where(claim => claimIds.Contains(claim.ClaimId))]);

        public Task<ClaimDetails?> GetClaimOrDefault(ClaimIdentification claimId) => throw new NotSupportedException();
    }
}
