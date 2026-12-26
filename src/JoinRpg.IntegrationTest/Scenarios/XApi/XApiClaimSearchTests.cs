using System.Net;
using System.Text.Json;
using JoinRpg.Data.Interfaces;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.IntegrationTest.TestInfrastructure;
using JoinRpg.Services.Interfaces;
using JoinRpg.Services.Interfaces.Characters;
using JoinRpg.Services.Interfaces.Projects;
using JoinRpg.WebPortal.Managers.Claims;
using JoinRpg.XGameApi.Contract;

namespace JoinRpg.IntegrationTest.Scenarios.XApi;

/// <summary>
/// Поиск заявок x-game-api — на настоящем SQL: проекция поиска и все её условия.
/// </summary>
[Collection("XApi")]
public class XApiClaimSearchTests(XApiMasterFixture fixture)
{
    [Fact]
    public async Task Search_ByStatus_SeparatesDeclinedAndOnHold()
    {
        var project = await CreateProjectWithClaims();

        (await Search(project, "")).ShouldBe(
            [project.Discussed, project.Approved, project.OnHold, project.Declined, project.Withdrawn], ignoreOrder: true);
        (await Search(project, "status=Active")).ShouldBe([project.Discussed, project.Approved], ignoreOrder: true);
        (await Search(project, "status=Discussion")).ShouldBe([project.Discussed]);
        (await Search(project, "status=Approved")).ShouldBe([project.Approved]);
        (await Search(project, "status=OnHold")).ShouldBe([project.OnHold]);
        (await Search(project, "status=Declined")).ShouldBe([project.Declined, project.Withdrawn], ignoreOrder: true);
        // Числом — как в остальных enum'ах x-game-api.
        (await Search(project, "status=4")).ShouldBe([project.OnHold]);
    }

    [Fact]
    public async Task Search_ByGroupTextIdAndMaster()
    {
        var project = await CreateProjectWithClaims();

        // Первая заявка — на персонажа в подгруппе, остальные — в корневой группе.
        (await Search(project, $"characterGroupId={project.ChildGroupId}")).ShouldBe([project.Discussed]);
        (await Search(project, $"characterGroupId={project.ParentGroupId}")).ShouldBe([project.Discussed]);
        (await Search(project, $"characterGroupId={project.RootGroupId}")).Length.ShouldBe(5);

        (await Search(project, $"query={project.Approved}")).ShouldContain(project.Approved);
        (await Search(project, $"query={Uri.EscapeDataString($"%заявка{project.Approved}")}")).ShouldBe([project.Approved]);

        // Ника у тестового игрока нет, поэтому отображаемое имя — часть email до «@»; домен искать нельзя.
        (await Search(project, $"query={project.DiscussedPlayerEmail.Split('@')[0].ToUpperInvariant()}")).ShouldBe([project.Discussed]);
        (await Search(project, $"query={Uri.EscapeDataString(project.DiscussedPlayerEmail)}")).ShouldBeEmpty();

        (await Search(project, $"responsibleMasterUserId={fixture.MasterUserId.Value}")).Length.ShouldBe(5);
        (await Search(project, "responsibleMasterUserId=999999")).ShouldBeEmpty();
    }

    [Fact]
    public async Task Search_FillsRow_AndSerializesEnumsAsNumbers()
    {
        var project = await CreateProjectWithClaims();

        var row = (await fixture.MasterClient.SearchClaimsAsync(project.Id, "status=Discussion")).Claims.ShouldHaveSingleItem();
        var details = await fixture.MasterClient.GetClaimAsync(project.Id, project.Discussed);

        row.CharacterId.ShouldBe(details.CharacterId);
        row.CharacterName.ShouldBe(details.CharacterName);
        row.PlayerUserId.ShouldBe(details.PlayerUserId);
        row.PlayerDisplayName.ShouldBe(project.DiscussedPlayerEmail.Split('@')[0]);
        row.PlayerDisplayName.ShouldBe(details.PlayerDisplayName);
        row.Status.ShouldBe(ClaimStatusEnum.AddedByUser);
        row.ResponsibleMasterUserId.ShouldBe(fixture.MasterUserId.Value);
        row.CreatedAt.ShouldBe(details.CreatedAt);
        row.UpdatedAt.ShouldBe(details.UpdatedAt);
        row.CommentDiscussionId.ShouldBeGreaterThan(0);
        row.CommentDiscussionId.ShouldBe(details.CommentDiscussionId);

        var response = await fixture.MasterClient.GetRawAsync($"/x-game-api/{project.Id.Value}/claims?status=OnHold");
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("claims")[0].GetProperty("status").GetInt32().ShouldBe((int)ClaimStatusEnum.OnHold);
    }

    [Fact]
    public async Task DeclinedClaim_DetailsAndCharacterClaims()
    {
        var project = await CreateProjectWithClaims();

        var details = await fixture.MasterClient.GetClaimAsync(project.Id, project.Declined);

        details.Status.ShouldBe(ClaimStatusEnum.DeclinedByMaster);
        details.DenialReason.ShouldBe(ClaimDenialReasonEnum.NotSuitable);
        details.MasterDeclinedAt.ShouldNotBeNull();
        details.PlayerContacts.Email.ShouldNotBeNullOrEmpty();

        var character = await fixture.MasterClient.GetCharacterAsync(project.Id, details.CharacterId);
        var claim = character.Claims.ShouldHaveSingleItem();
        claim.ClaimId.ShouldBe(project.Declined);
        claim.Status.ShouldBe(ClaimStatusEnum.DeclinedByMaster);
        claim.CommentDiscussionId.ShouldBe(details.CommentDiscussionId);
    }

    /// <summary>Пачка заявок — тот же метод, которым пользуется MCP get_claims.</summary>
    [Fact]
    public async Task GetClaimsByIds_SkipsClaimsOfOtherProject()
    {
        var project = await CreateProjectWithClaims();
        var other = await CreateProjectWithClaims();

        var claims = await fixture.Factory.Services.RunAsAsync(
            fixture.MasterUserId,
            sp => sp.GetRequiredService<IClaimApiViewService>()
                .GetClaimsByIds(project.Id, [project.Withdrawn, other.Approved, 999999, project.Approved]));

        claims.Select(claim => claim.ClaimId).ShouldBe([project.Withdrawn, project.Approved]);
    }

    [Fact]
    public async Task Search_Errors()
    {
        (await Status(fixture.MasterClient, "characterGroupId=999999")).ShouldBe(HttpStatusCode.NotFound);
        (await Status(fixture.MasterClient, "status=NoSuchStatus")).ShouldBe(HttpStatusCode.BadRequest);
        (await Status(fixture.AnonymousXApiClient, "")).ShouldBe(HttpStatusCode.Unauthorized);

        const string password = "Password123!";
        var (_, email) = await TestUserProjectHelpers.CreateTestUserWithEmailAsync(fixture.Factory.Services, password: password);
        var player = await XApiClient.CreateXApiClient(fixture.Factory.CreateClient(), email, password);
        (await Status(player, "")).ShouldBe(HttpStatusCode.Forbidden);

        async Task<HttpStatusCode> Status(XApiClient client, string filter)
            => (await client.GetRawAsync($"/x-game-api/{fixture.ProjectId.Value}/claims?{filter}")).StatusCode;
    }

    private async Task<int[]> Search(ProjectWithClaims project, string filter)
    {
        var result = await fixture.MasterClient.SearchClaimsAsync(project.Id, filter);
        result.TotalCount.ShouldBe(result.Claims.Length);
        return [.. result.Claims.Select(claim => claim.ClaimId)];
    }

    /// <summary>Проект, где есть по заявке в каждой группе статусов.</summary>
    private async Task<ProjectWithClaims> CreateProjectWithClaims()
    {
        var projectId = await fixture.CreateNewProject(fixture.MasterUserId);
        await fixture.OpenClaims(projectId);

        var (root, parent, child) = await fixture.Factory.Services.RunAsAsync(fixture.MasterUserId, async sp =>
        {
            var groups = sp.GetRequiredService<ICharacterGroupService>();
            var root = (await sp.GetRequiredService<IProjectMetadataRepository>().GetProjectMetadata(projectId)).GroupTree.RootGroupId;
            var parent = await groups.AddCharacterGroup(projectId, "Двор", isPublic: true, [root], "");
            var child = await groups.AddCharacterGroup(projectId, "Стража", isPublic: true, [parent], "");
            return (root, parent, child);
        });

        var (discussed, email) = await AddClaim(await CreateCharacter(child));
        var (approved, _) = await AddClaim(await CreateCharacter(root));
        var (onHold, _) = await AddClaim(await CreateCharacter(root));
        var (declined, _) = await AddClaim(await CreateCharacter(root));
        var withdrawer = await fixture.CreatePlayer();
        var withdrawn = await fixture.AddClaimFromPlayer(await CreateCharacter(root), withdrawer);

        await fixture.ApproveClaim(approved);
        await fixture.Factory.Services.RunAsAsync(
            fixture.MasterUserId, sp => sp.GetRequiredService<IClaimService>().OnHoldByMaster(onHold, "Подождите"));
        await fixture.Factory.Services.RunAsAsync(
            fixture.MasterUserId,
            sp => sp.GetRequiredService<IClaimService>()
                .DeclineByMaster(declined, ClaimDenialReason.NotSuitable, "Нет", deleteCharacter: false));
        await fixture.Factory.Services.RunAsAsync(
            withdrawer, sp => sp.GetRequiredService<IClaimService>().DeclineByPlayer(withdrawn, "Передумал"));

        return new ProjectWithClaims(
            projectId, root.CharacterGroupId, parent.CharacterGroupId, child.CharacterGroupId,
            discussed.ClaimId, email, approved.ClaimId, onHold.ClaimId, declined.ClaimId, withdrawn.ClaimId);

        // Через сервис, а не x-game-api: там группу персонажа не задать.
        Task<CharacterIdentification> CreateCharacter(CharacterGroupIdentification groupId)
            => fixture.Factory.Services.RunAsAsync(fixture.MasterUserId, async sp =>
            {
                var projectInfo = await sp.GetRequiredService<IProjectMetadataRepository>().GetProjectMetadata(projectId);
                return await sp.GetRequiredService<ICharacterService>().AddCharacter(new AddCharacterRequest(
                    projectId, [groupId], CharacterTypeInfo.Default(), FieldLayerContainer.Empty(projectInfo)));
            });

        async Task<(ClaimIdentification ClaimId, string Email)> AddClaim(CharacterIdentification characterId)
        {
            var (playerId, playerEmail) = await fixture.CreatePlayerWithEmail();
            return (await fixture.AddClaimFromPlayer(characterId, playerId), playerEmail);
        }
    }

    private sealed record ProjectWithClaims(
        ProjectIdentification Id,
        int RootGroupId,
        int ParentGroupId,
        int ChildGroupId,
        int Discussed,
        string DiscussedPlayerEmail,
        int Approved,
        int OnHold,
        int Declined,
        int Withdrawn);
}
