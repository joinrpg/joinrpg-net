using System.Net;
using System.Text.Json;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.IntegrationTest.TestInfrastructure;
using JoinRpg.Services.Interfaces.ProjectAccess;
using JoinRpg.XGameApi.Contract;

namespace JoinRpg.IntegrationTest.Scenarios.XApi;

/// <summary>
/// Список мастеров проекта в x-game-api (#6668) — роль и описание читаются из настоящей БД.
/// </summary>
[Collection("XApi")]
public class XApiMastersTests(XApiMasterFixture fixture)
{
    [Fact]
    public async Task ReturnsHiddenMaster_WithoutContacts()
    {
        var projectId = await fixture.CreateNewProject(fixture.MasterUserId);
        using var scope = fixture.Factory.Services.CreateScope();
        var (masterId, _) = await TestUserProjectHelpers.CreateTestUserWithEmailAsync(scope.ServiceProvider);
        await fixture.Factory.Services.RunAsAsync(fixture.MasterUserId, async sp =>
        {
            var service = sp.GetRequiredService<IProjectAccessService>();
            await service.GrantAccess(new GrantAccessRequest
            {
                ProjectId = projectId,
                UserId = masterId,
                Role = new("Мастер"),
                Permissions = [Permission.CanManageClaims],
                ExternalKeys = [new("can_view_economic_data"), new("can_change_player_spells")],
            });
            await service.ChangeMasterProfile(new ChangeMasterProfileRequest
            {
                ProjectId = projectId,
                UserId = masterId,
                Role = new("Мастер по боёвке"),
                Description = new MarkdownString("**Боёвка** и полигон"),
                IsPublic = false,
            });
        });

        var masters = await fixture.MasterClient.GetMastersAsync(projectId);

        masters.Select(m => m.UserId).ShouldBe([fixture.MasterUserId.Value, masterId.Value], ignoreOrder: true);
        var master = masters.Single(m => m.UserId == masterId.Value);
        master.Role.ShouldBe("Мастер по боёвке");
        master.Description.ShouldBe("**Боёвка** и полигон");
        master.Permissions.ShouldBe([MasterPermissionApi.CanManageClaims]);
        // Правка профиля ключи не трогает.
        master.ExternalKeys.ShouldBe(["can_view_economic_data", "can_change_player_spells"]);
        var owner = masters.Single(m => m.UserId == fixture.MasterUserId.Value);
        owner.Description.ShouldBeNull();
        owner.ExternalKeys.ShouldBeEmpty();

        var json = await (await fixture.MasterClient.GetRawAsync($"/x-game-api/{projectId.Value}/masters")).Content.ReadAsStringAsync();
        json.ShouldNotContain("@");
        // Числом — как в остальных enum'ах x-game-api.
        JsonDocument.Parse(json).RootElement.EnumerateArray()
            .Single(m => m.GetProperty("userId").GetInt32() == masterId.Value)
            .GetProperty("permissions")[0].GetInt32().ShouldBe((int)MasterPermissionApi.CanManageClaims);
    }

    [Fact]
    public async Task WithoutAuth_Returns401()
        => (await fixture.AnonymousXApiClient.GetRawAsync($"/x-game-api/{fixture.ProjectId.Value}/masters"))
            .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

    [Fact]
    public async Task NotMaster_Returns403()
    {
        using var scope = fixture.Factory.Services.CreateScope();
        var (otherUserId, _) = await TestUserProjectHelpers.CreateTestUserWithEmailAsync(scope.ServiceProvider);
        var foreignProjectId = await fixture.CreateNewProject(otherUserId);

        (await fixture.MasterClient.GetRawAsync($"/x-game-api/{foreignProjectId.Value}/masters"))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}
