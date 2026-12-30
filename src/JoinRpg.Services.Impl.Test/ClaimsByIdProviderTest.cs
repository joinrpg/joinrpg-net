using JoinRpg.DataModel;
using JoinRpg.DataModel.Mocks;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.Services.Impl.Search.Providers;

namespace JoinRpg.Services.Impl.Test;

public class ClaimsByIdProviderTest
{
    private readonly MockedProject mock = new();
    private readonly Claim claim;
    private readonly ClaimsByIdProvider provider;

    public ClaimsByIdProviderTest()
    {
        claim = mock.CreateClaim(mock.Character, mock.Player);
        provider = new ClaimsByIdProvider(new FakeProjectMetadataRepository(mock), new FakeClaimInfoRepository(mock));
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("заявка", true)]
    [InlineData("%заявка", true)]
    public async Task Master_FindsClaimById(string prefix, bool isPerfectMatch)
    {
        var results = await provider.SearchAsync(mock.Master.UserId, $"{prefix}{claim.ClaimId}", projectId: null);

        var result = results.ShouldHaveSingleItem();
        result.LinkType.ShouldBe(LinkType.Claim);
        result.Name.ShouldBe(mock.Character.CharacterName);
        result.Identification.ShouldBe(claim.ClaimId.ToString());
        result.ProjectId.ShouldBe(mock.Project.ProjectId);
        result.IsPublic.ShouldBeFalse();
        result.IsActive.ShouldBeTrue();
        result.IsPerfectMatch.ShouldBe(isPerfectMatch);
    }

    [Fact]
    public async Task DeclinedClaim_IsFoundAsInactive()
    {
        claim.ClaimStatus = ClaimStatus.DeclinedByMaster;

        var results = await provider.SearchAsync(mock.Master.UserId, $"{claim.ClaimId}", projectId: null);

        results.ShouldHaveSingleItem().IsActive.ShouldBeFalse();
    }

    [Fact]
    public async Task NonMaster_DoesNotFindClaim()
    {
        (await provider.SearchAsync(mock.Player.UserId, $"{claim.ClaimId}", projectId: null)).ShouldBeEmpty();
        (await provider.SearchAsync(currentUserId: null, $"{claim.ClaimId}", projectId: null)).ShouldBeEmpty();
    }

    [Fact]
    public async Task ProjectScope_IsRespected()
    {
        var ownProject = mock.ProjectInfo.ProjectId;
        var otherProject = new ProjectIdentification(ownProject.Value + 1);

        _ = (await provider.SearchAsync(mock.Master.UserId, $"{claim.ClaimId}", ownProject)).ShouldHaveSingleItem();
        (await provider.SearchAsync(mock.Master.UserId, $"{claim.ClaimId}", otherProject)).ShouldBeEmpty();
    }

    [Fact]
    public async Task MissingClaim_IsNotFound()
        => (await provider.SearchAsync(mock.Master.UserId, "999999", projectId: null)).ShouldBeEmpty();
}
