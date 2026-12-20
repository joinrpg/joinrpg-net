using System.Net;
using System.Text.Json;
using JoinRpg.Data.Interfaces;
using JoinRpg.DomainTypes;
using JoinRpg.IntegrationTest.TestInfrastructure;
using JoinRpg.XGameApi.Contract;

namespace JoinRpg.IntegrationTest.Scenarios.XApi;

/// <summary>
/// Поиск персонажа по имени через x-game-api (#6511) — тот же поиск, что у MCP search_characters.
/// </summary>
[Collection("XApi")]
public class XApiCharacterSearchTests(XApiMasterFixture fixture)
{
    [Fact]
    public async Task Search_ByPartOfName_FindsOnlyMatchingCharacter()
    {
        var projectId = await fixture.CreateNewProject(fixture.MasterUserId);
        var wanted = await CreateNamedCharacter(projectId, "Белоснежка Озёрная");
        var other = await CreateNamedCharacter(projectId, "Гном Ворчун");

        var result = await fixture.MasterClient.SearchCharactersAsync(projectId, "снежка");

        var found = result.ShouldHaveSingleItem();
        found.CharacterId.ShouldBe(wanted.CharacterId);
        found.CharacterName.ShouldBe("Белоснежка Озёрная");
        result.Select(r => r.CharacterId).ShouldNotContain(other.CharacterId);
    }

    [Fact]
    public async Task Search_DoesNotLeakCharactersOfOtherProject()
    {
        var projectId = await fixture.CreateNewProject(fixture.MasterUserId);
        var otherProjectId = await fixture.CreateNewProject(fixture.MasterUserId);
        _ = await CreateNamedCharacter(otherProjectId, "Чужой Кощей");

        var result = await fixture.MasterClient.SearchCharactersAsync(projectId, "Кощей");

        result.ShouldBeEmpty();
    }

    [Fact]
    public async Task Search_ByCharacterKeywordAndId_ReturnsPerfectMatch()
    {
        var projectId = await fixture.CreateNewProject(fixture.MasterUserId);
        var wanted = await CreateNamedCharacter(projectId, "Баба Яга");

        var result = await fixture.MasterClient.SearchCharactersAsync(projectId, $"персонаж{wanted.CharacterId}");

        var found = result.ShouldHaveSingleItem();
        found.CharacterId.ShouldBe(wanted.CharacterId);
        found.IsPerfectMatch.ShouldBeTrue();
    }

    [Fact]
    public async Task Search_WithoutAuth_Fails()
    {
        await Should.ThrowAsync<HttpRequestException>(
            () => fixture.AnonymousXApiClient.SearchCharactersAsync(fixture.ProjectId.Value, "Кощей"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("?name=")]
    [InlineData("?name=%20")]
    public async Task Search_WithoutName_Returns400(string query)
    {
        var response = await fixture.MasterClient.GetRawAsync(
            $"/x-game-api/{fixture.ProjectId.Value}/characters/search{query}");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    private async Task<XGameApi.Contract.CharacterHeader> CreateNamedCharacter(ProjectIdentification projectId, string name)
    {
        var nameFieldId = await fixture.Factory.Services.RunAsAsync(fixture.MasterUserId, async sp =>
        {
            var projectInfo = await sp.GetRequiredService<IProjectMetadataRepository>().GetProjectMetadata(projectId);
            return (projectInfo.CharacterNameField
                ?? throw new InvalidOperationException("В проекте нет поля имени персонажа")).Id.ProjectFieldId;
        });

        return await fixture.MasterClient.CreateCharacterAsync(projectId, new CreateCharacterRequest
        {
            FieldValues = new() { [nameFieldId] = JsonSerializer.SerializeToElement(name) },
        });
    }
}
