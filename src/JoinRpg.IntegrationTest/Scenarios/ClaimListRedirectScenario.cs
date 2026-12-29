using System.Net;
using JoinRpg.IntegrationTest.TestInfrastructure;

namespace JoinRpg.IntegrationTest.Scenarios;

/// <summary>
/// Id группы и мастера из старых адресов списков заявок доходят до фильтра грида (ADR027 §6).
/// Биндинг виден только на настоящем запросе: без id фильтр молча пропал бы, а 301 закешировался.
/// </summary>
[Collection(SmokeCollection.Name)]
public class ClaimListRedirectScenario(SmokeProjectFixture fixture)
{
    [Theory]
    [InlineData("roles/43014/claims?export=xlsx", "?characterGroupId=CharacterGroupId%28{0}-43014%29&export=xlsx")]
    [InlineData("claims/DiscussingForGroup?CharacterGroupId=43014", "?status=Discussion&characterGroupId=CharacterGroupId%28{0}-43014%29")]
    [InlineData("claims/for-master/51", "?responsibleMasterId=51")]
    [InlineData("claims/ResponsibleOnHold?ResponsibleMasterId=51", "?status=OnHold&responsibleMasterId=51")]
    public async Task OldAddressKeepsFilter(string oldAddress, string expectedQuery)
    {
        var projectId = fixture.ProjectId.Value;

        var response = await fixture.MasterClient.GetAsync($"{projectId}/{oldAddress}");

        response.StatusCode.ShouldBe(HttpStatusCode.MovedPermanently);
        response.Headers.Location.ShouldNotBeNull()
            .PathAndQuery.ShouldBe($"/{projectId}/claims{string.Format(expectedQuery, projectId)}");
    }

    [Theory]
    [InlineData("claims/DiscussingForGroup?export=xlsx")]
    [InlineData("claims/for-master/abc")]
    public async Task OldAddressWithoutIdIsNotFound(string oldAddress)
    {
        var response = await fixture.MasterClient.GetAsync($"{fixture.ProjectId.Value}/{oldAddress}");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
