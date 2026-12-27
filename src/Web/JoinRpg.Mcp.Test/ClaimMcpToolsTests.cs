using System.Text.Json;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DomainTypes;
using JoinRpg.WebPortal.Managers.Claims;
using JoinRpg.XGameApi.Contract;
using ModelContextProtocol;

namespace JoinRpg.Mcp.Test;

public class ClaimMcpToolsTests
{
    private static readonly ProjectIdentification ProjectId = new(1);

    [Fact]
    public async Task GetClaims_DropsContactsAndKeepsTheRest()
    {
        var result = await CreateTools(CreateClaim(10)).GetClaims(Claims(10));

        var claim = result.ShouldHaveSingleItem();
        claim.ClaimId.ShouldBe(new ClaimIdentification(1, 10));
        claim.CharacterId.ShouldBe(new CharacterIdentification(1, 20));
        claim.CharacterName.ShouldBe("Character");
        claim.PlayerUserId.ShouldBe(new UserIdentification(30));
        claim.PlayerDisplayName.ShouldBe("Nick");
        claim.Status.ShouldBe(ClaimStatusEnum.DeclinedByMaster);
        claim.DenialReason.ShouldBe(ClaimDenialReasonEnum.NotRespond);
        claim.ResponsibleMasterUserId.ShouldBe(new UserIdentification(40));
        claim.CommentDiscussionId.ShouldBe(new ProjectDiscussionIdentification(1, 50));
        claim.CreatedAt.ShouldBe(new DateTime(2026, 1, 1));
        claim.UpdatedAt.ShouldBe(new DateTime(2026, 1, 2));
        claim.MasterAcceptedAt.ShouldBe(new DateTime(2026, 1, 3));
        claim.MasterDeclinedAt.ShouldBe(new DateTime(2026, 1, 4));
        claim.PlayerDeclinedAt.ShouldBe(new DateTime(2026, 1, 5));
        claim.CheckedInAt.ShouldBe(new DateTime(2026, 1, 6));
        claim.Fields[0].Value.ShouldBe("FieldValue");
        claim.FeePaid.ShouldBe(300);
        claim.FeeDue.ShouldBe(700);
        claim.PaidInFull.ShouldBeFalse();

        var json = JsonSerializer.Serialize(result, McpToolRegistration.SerializerOptions);
        foreach (var secret in new[] { "secret@example.com", "SecretPhone", "SecretVk", "SecretTelegram", "987654321" })
        {
            json.ShouldNotContain(secret);
        }
    }

    /// <summary>Чем заполнено значение, решает тип поля из метаданных проекта.</summary>
    [Fact]
    public async Task GetClaims_FieldsWithIds_AreTyped()
    {
        var fields = (await CreateTools(CreateClaim(10)).GetClaims(Claims(10))).ShouldHaveSingleItem().Fields;

        fields[1].ProjectFieldId.ShouldBe(new ProjectFieldIdentification(1, 6));
        fields[1].Value.ShouldBeNull();
        fields[1].VariantIds.ShouldBe([new ProjectFieldVariantIdentification(1, 6, 3), new ProjectFieldVariantIdentification(1, 6, 4)]);
        fields[1].DisplayString.ShouldBe("Эльф, Гном");
        fields[2].Value.ShouldBeNull();
        fields[2].UserIds.ShouldBe([new UserIdentification(30), new UserIdentification(31)]);
        fields[2].DisplayString.ShouldBeNull();
    }

    /// <summary>В MCP enum'ы уходят строками: число модели ничего не говорит.</summary>
    [Fact]
    public async Task GetClaims_EnumsAreStrings()
    {
        var result = await CreateTools(CreateClaim(10)).GetClaims(Claims(10));

        var claim = JsonSerializer.SerializeToElement(result, McpToolRegistration.SerializerOptions)[0];
        claim.GetProperty("status").GetString().ShouldBe("DeclinedByMaster");
        claim.GetProperty("denialReason").GetString().ShouldBe("NotRespond");
    }

    [Fact]
    public async Task GetClaims_EmptyList_Throws()
        => (await Should.ThrowAsync<McpException>(() => CreateTools().GetClaims([]))).Message.ShouldContain("claimIds");

    [Fact]
    public async Task GetClaims_TooManyIds_Throws()
    {
        int[] atLimit = [.. Enumerable.Range(1, ClaimMcpTools.MaxClaimsPerCall)];
        var tools = CreateTools([.. atLimit.Select(CreateClaim)]);

        (await tools.GetClaims(Claims(atLimit))).Count.ShouldBe(ClaimMcpTools.MaxClaimsPerCall);
        _ = await Should.ThrowAsync<McpException>(() => tools.GetClaims(Claims([.. atLimit, 1000])));
    }

    [Fact]
    public async Task GetClaims_UnknownIds_ThrowsAndListsThem()
        => (await Should.ThrowAsync<McpException>(() => CreateTools(CreateClaim(10)).GetClaims(Claims(10, 777, 888))))
            .Message.ShouldContain("Не найдены заявки: ClaimId(1-777), ClaimId(1-888).");

    [Fact]
    public async Task SearchClaims_PassesFilters()
    {
        var service = new FakeClaimApiViewService([]);
        var tools = CreateTools(service);

        _ = await tools.SearchClaims(ProjectId);
        service.LastFilter.ShouldBe(new ClaimSearchFilter());

        _ = await tools.SearchClaims(ProjectId, "граф", ClaimStatusFilterEnum.Declined, new(1, 2), new(3));
        service.LastFilter.ShouldBe(new ClaimSearchFilter(
            "граф",
            ClaimStatusFilterEnum.Declined,
            new CharacterGroupIdentification(new ProjectIdentification(1), 2),
            new UserIdentification(3)));
    }

    [Theory]
    [InlineData("ClaimId(1-123)", "заявка123")]
    [InlineData(" ClaimId(1-123) ", "заявка123")]
    [InlineData("123", "123")]
    [InlineData("заявка123", "заявка123")]
    public async Task SearchClaims_UnderstandsClaimId(string query, string expected)
    {
        var service = new FakeClaimApiViewService([]);

        _ = await CreateTools(service).SearchClaims(ProjectId, query);

        service.LastFilter!.Query.ShouldBe(expected);
    }

    /// <summary>Иначе такая строка ушла бы в поиск по имени и молча ничего не нашла.</summary>
    [Theory]
    [InlineData("ClaimId(2-123)", "не предоставлен")]
    [InlineData("ClaimId(123)", "Ожидается id вида ClaimId(1-2)")]
    [InlineData("claimid(1-123)", "Ожидается id вида ClaimId(1-2)")]
    public async Task SearchClaims_WrongClaimId_IsRefused(string query, string expected)
    {
        var service = new FakeClaimApiViewService([]);

        (await Should.ThrowAsync<McpException>(() => CreateTools(service).SearchClaims(ProjectId, query))).Message.ShouldContain(expected);
        service.LastFilter.ShouldBeNull();
    }

    [Fact]
    public async Task SearchClaims_UnknownGroup_ThrowsClearError()
        => (await Should.ThrowAsync<McpException>(
                () => CreateTools().SearchClaims(ProjectId, characterGroupId: new(1, FakeClaimApiViewService.UnknownGroupId))))
            .Message.ShouldContain("CharacterGroupId(1-404)");

    private static List<ClaimIdentification> Claims(params int[] ids) => [.. ClaimIdentification.FromList(ids, ProjectId)];

    private static ClaimMcpTools CreateTools(params ClaimDetails[] claims) => CreateTools(new FakeClaimApiViewService(claims));

    private static ClaimMcpTools CreateTools(IClaimApiViewService service)
        => new(service, new CreateCharacterMcpToolTests.FakeProjects(), McpPersonalDataTests.CreateAuthContext("1"));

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
        Fields =
        [
            new FieldValue { ProjectFieldId = 5, Value = "FieldValue", DisplayString = "FieldValue" },
            new FieldValue { ProjectFieldId = 6, Value = "3,4", DisplayString = "Эльф, Гном" },
            new FieldValue { ProjectFieldId = 7, Value = "30,31", DisplayString = "30,31" },
        ],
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
