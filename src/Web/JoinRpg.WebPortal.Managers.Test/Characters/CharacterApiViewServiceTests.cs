using System.Text.Json;
using JoinRpg.Data.Interfaces;
using JoinRpg.Data.Interfaces.Characters;
using JoinRpg.DataModel;
using JoinRpg.DataModel.Mocks;
using JoinRpg.Domain;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.Services.Interfaces.Characters;
using JoinRpg.WebPortal.Managers.Characters;
using CharacterInfo = JoinRpg.DomainTypes.Characters.CharacterInfo;
using ClaimStatusEnum = JoinRpg.XGameApi.Contract.ClaimStatusEnum;

namespace JoinRpg.WebPortal.Managers.Test.Characters;

/// <summary>
/// <see cref="CharacterApiViewService"/> — общий слой над x-api и (в будущем) MCP-инструментами
/// (ADR012 §4). В отличие от x-api-контроллера, чей единственный барьер сегодня — атрибут
/// <c>[XGameMasterAuthorize]</c>, сервис обязан проверять права мастера сам: MCP через этот
/// атрибут не проходит вообще.
/// </summary>
public class CharacterApiViewServiceTests
{
    private MockedProject Mock { get; } = new MockedProject();

    private CharacterApiViewService CreateService(int userId) =>
        new(
            new FakeCharacterRepository(Mock),
            new ThrowingCharacterInfoRepository(),
            new ThrowingClaimInfoRepository(),
            new ThrowingCharacterService(),
            new FakeProjectMetadataRepository(Mock.ProjectInfo),
            new FakeCurrentUserAccessor(userId));

    [Fact]
    public async Task GetCharacterHeaders_Master_ReturnsHeaders()
    {
        var service = CreateService(Mock.Master.UserId);

        var headers = await service.GetCharacterHeaders(Mock.ProjectInfo.ProjectId, modifiedSince: null);

        headers.ShouldContain(h => h.CharacterId == Mock.Character.CharacterId);
    }

    [Fact]
    public async Task GetCharacterHeaders_NonMaster_ThrowsNoAccessToProjectException()
    {
        var service = CreateService(userId: 12345);

        await Should.ThrowAsync<NoAccessToProjectException>(
            () => service.GetCharacterHeaders(Mock.ProjectInfo.ProjectId, modifiedSince: null));
    }

    [Fact]
    public async Task GetCharacterInfo_NonMaster_ThrowsBeforeLoadingCharacter()
    {
        // ThrowingCharacterInfoRepository бросает, если до него дойдёт вызов, —
        // значит NoAccessToProjectException вместо него доказывает, что проверка прав идёт раньше.
        var service = CreateService(userId: 12345);
        var characterId = new CharacterIdentification(Mock.ProjectInfo.ProjectId, Mock.Character.CharacterId);

        await Should.ThrowAsync<NoAccessToProjectException>(() => service.GetCharacterInfo(characterId));
    }

    [Fact]
    public async Task GetCharactersByIds_NonMaster_ThrowsBeforeLoadingCharacters()
    {
        var service = CreateService(userId: 12345);

        await Should.ThrowAsync<NoAccessToProjectException>(
            () => service.GetCharactersByIds(Mock.ProjectInfo.ProjectId, [Mock.Character.CharacterId]));
    }

    [Fact]
    public async Task ListCharactersByGroup_NonMaster_ThrowsBeforeLoadingCharacters()
    {
        var service = CreateService(userId: 12345);
        var groupId = new CharacterGroupIdentification(Mock.ProjectInfo.ProjectId, Mock.Group.CharacterGroupId);

        await Should.ThrowAsync<NoAccessToProjectException>(() => service.ListCharactersByGroup(groupId));
    }

    [Fact]
    public async Task GetCharactersByIds_ReturnsClaimsInAllStatuses()
    {
        var approved = Mock.CreateApprovedClaim(Mock.Character, Mock.Player);
        approved.CommentDiscussionId = 501;
        var declined = Mock.CreateClaim(Mock.Character, Mock.Player);
        declined.ClaimStatus = ClaimStatus.DeclinedByMaster;
        declined.CommentDiscussionId = 502;
        var withdrawn = Mock.CreateClaim(Mock.Character, Mock.Player);
        withdrawn.ClaimStatus = ClaimStatus.DeclinedByUser;
        withdrawn.CommentDiscussionId = 503;
        var service = new CharacterApiViewService(
            new FakeCharacterRepository(Mock),
            new FakeCharacterInfoRepository(Mock),
            new FakeClaimInfoRepository(Mock),
            new ThrowingCharacterService(),
            new FakeProjectMetadataRepository(Mock),
            new FakeCurrentUserAccessor(Mock.Master.UserId));

        var character = (await service.GetCharactersByIds(Mock.ProjectInfo.ProjectId, [Mock.Character.CharacterId]))
            .ShouldHaveSingleItem();

        character.Claims.Select(claim => (claim.ClaimId, claim.Status, claim.CommentDiscussionId)).ShouldBe(
        [
            (approved.ClaimId, ClaimStatusEnum.Approved, 501),
            (declined.ClaimId, ClaimStatusEnum.DeclinedByMaster, 502),
            (withdrawn.ClaimId, ClaimStatusEnum.DeclinedByUser, 503),
        ]);
    }

    // Поле, которого нет в проекте, — ошибка тела запроса (400), а не «не найдено» (404, #6504).
    // ThrowingCharacterService доказывает, что до сервиса персонажей дело не дошло.
    [Fact]
    public async Task CreateCharacter_UnknownField_ThrowsArgumentException()
    {
        var service = CreateService(Mock.Master.UserId);
        var request = new JoinRpg.XGameApi.Contract.CreateCharacterRequest
        {
            FieldValues = new() { [9999] = JsonSerializer.SerializeToElement("ghost") },
        };

        var ex = await Should.ThrowAsync<ArgumentException>(
            () => service.CreateCharacter(Mock.ProjectInfo.ProjectId, request));

        ex.InnerException.ShouldBeOfType<JoinRpgEntityNotFoundException>();
    }

    // true — отдельный случай: для него тип поля узнаётся ещё при разборе значений.
    [Theory]
    [InlineData("ghost")]
    [InlineData(true)]
    public async Task SetCharacterFields_UnknownField_ThrowsArgumentException(object value)
    {
        var service = CreateService(Mock.Master.UserId);
        var characterId = new CharacterIdentification(Mock.ProjectInfo.ProjectId, Mock.Character.CharacterId);

        var ex = await Should.ThrowAsync<ArgumentException>(
            () => service.SetCharacterFields(characterId, new() { [9999] = JsonSerializer.SerializeToElement(value) }));

        ex.InnerException.ShouldBeOfType<JoinRpgEntityNotFoundException>();
    }

    private sealed class FakeCharacterRepository(MockedProject mock) : ICharacterRepository
    {
        public Task<IReadOnlyCollection<JoinRpg.Data.Interfaces.CharacterHeader>> GetCharacterHeaders(int projectId, DateTime? modifiedSince) =>
            Task.FromResult<IReadOnlyCollection<JoinRpg.Data.Interfaces.CharacterHeader>>(
                [.. mock.Project.Characters.Select(c => new JoinRpg.Data.Interfaces.CharacterHeader { CharacterId = c.CharacterId, UpdatedAt = DateTime.UtcNow, IsActive = c.IsActive })]);

        public Task<IReadOnlyCollection<Character>> GetCharacters(IReadOnlyCollection<CharacterIdentification> characterIds) => throw new NotImplementedException();
        [Obsolete]
        public Task<Character> GetCharacterAsync(int projectId, int characterId) => throw new NotImplementedException();
        public Task<Character> GetCharacterAsync(CharacterIdentification characterId) => throw new NotImplementedException();
        public Task<Character> GetCharacterWithGroups(int projectId, int characterId) => throw new NotImplementedException();
        public Task<Character> GetCharacterWithDetails(int projectId, int characterId) => throw new NotImplementedException();
        public Task<IEnumerable<Character>> GetAvailableCharacters(ProjectIdentification projectId) => throw new NotImplementedException();
        public Task<IEnumerable<Character>> GetAvailableNonSlotCharacters(ProjectIdentification projectId) => throw new NotImplementedException();
        public Task<IEnumerable<Character>> GetAvailableTemplateCharacters(ProjectIdentification projectId) => throw new NotImplementedException();
        public Task<IEnumerable<Character>> GetAllCharacters(int projectId) => throw new NotImplementedException();
        public Task<IEnumerable<Character>> GetActiveTemplateCharacters(int projectId) => throw new NotImplementedException();
        public Task<IReadOnlyCollection<Character>> LoadCharactersWithGroups(ProjectIdentification projectId) => throw new NotImplementedException();
        public void Dispose() { }
    }

    /// <summary>
    /// Не фейк, а утверждение: если сервис всё-таки полезет за персонажем, тест упадёт. Общий
    /// <c>JoinRpg.DataModel.Mocks.Fakes.FakeCharacterInfoRepository</c> здесь не годится именно
    /// потому, что он честно отдал бы данные и проверка порядка стала бы бессмысленной.
    /// </summary>
    private sealed class ThrowingCharacterInfoRepository : ICharacterInfoRepository
    {
        public Task<CharacterInfo?> GetCharacterInfoOrDefault(CharacterIdentification characterId) => throw new NotImplementedException();
        public Task<CharacterInfo?> GetCharacterInfoOrDefault(CharacterIdentification characterId, ProjectInfo projectInfo) => throw new NotSupportedException();
        public Task<IReadOnlyCollection<CharacterInfo>> GetCharacterInfos(IReadOnlyCollection<CharacterIdentification> characterIds) => throw new NotImplementedException();
        public Task<IReadOnlyCollection<CharacterInfo>> GetCharacterInfosByClaims(IReadOnlyCollection<ClaimIdentification> claimIds) => throw new NotImplementedException();
        public Task<IReadOnlyCollection<CharacterInfo>> GetCharacterInfosByPlayer(ProjectIdentification projectId, UserIdentification playerId, ClaimStatusSpec claimStatusSpec) => throw new NotImplementedException();
        public Task<IReadOnlyCollection<CharacterInfo>> GetCharacterInfosByGroups(ProjectIdentification projectId, IReadOnlyCollection<CharacterGroupIdentification> groupIds, CharacterStatusSpec spec = CharacterStatusSpec.Any) => throw new NotImplementedException();
        public Task<IReadOnlyCollection<CharacterInfo>> GetAllCharacterInfos(ProjectIdentification projectId, CharacterStatusSpec spec = CharacterStatusSpec.Any) => throw new NotImplementedException();
        public Task<IReadOnlyCollection<CharacterListEntry>> GetCharactersForList(ProjectIdentification projectId, CharacterStatusSpec spec = CharacterStatusSpec.Any) => throw new NotImplementedException();
        public Task<IReadOnlyCollection<CharacterLinkEntry>> GetCharactersForLinks(ProjectIdentification projectId, IReadOnlyCollection<CharacterIdentification> characterIds, IReadOnlyCollection<CharacterGroupIdentification> activeInGroupIds) => throw new NotImplementedException();
        public Task<DateTime?> GetLastUpdatedAt(ProjectIdentification projectId, CharacterStatusSpec spec) => throw new NotImplementedException();
    }

    /// <summary>Проверяемые сценарии до заявок и игроков не доходят.</summary>
    private sealed class ThrowingClaimInfoRepository : IClaimInfoRepository
    {
        public Task<ClaimIdentification?> GetClaimIdOrDefault(int claimId) => throw new NotImplementedException();
        public Task<ClaimInfo?> GetClaimInfoOrDefault(ClaimIdentification claimId) => throw new NotImplementedException();
        public Task<ClaimInCharacter?> GetClaimInCharacterOrDefault(ClaimIdentification claimId) => throw new NotImplementedException();
        public Task<IReadOnlyDictionary<ClaimIdentification, ClaimInfo>> GetClaimInfos(IReadOnlyCollection<ClaimIdentification> claimIds) => throw new NotImplementedException();
        public Task<IReadOnlyDictionary<CharacterIdentification, ClaimInfo>> GetApprovedClaimInfos(IReadOnlyCollection<CharacterInfo> characters) => throw new NotImplementedException();
    }

    private sealed class ThrowingCharacterService : ICharacterService
    {
        public Task<CharacterIdentification> AddCharacter(AddCharacterRequest addCharacterRequest) => throw new NotImplementedException();
        public Task DeleteCharacter(DeleteCharacterRequest deleteCharacterRequest) => throw new NotImplementedException();
        public Task EditCharacter(EditCharacterRequest editCharacterRequest) => throw new NotImplementedException();
        public Task SetTypeSettings(CharacterIdentification characterId, CharacterTypeInfo characterTypeInfo) => throw new NotImplementedException();
        public Task SetFields(CharacterIdentification characterId, FieldLayerContainer fieldsToSet) => throw new NotImplementedException();
    }
}
