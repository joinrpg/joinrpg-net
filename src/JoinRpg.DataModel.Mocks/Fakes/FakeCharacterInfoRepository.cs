using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Data.Interfaces.Characters;
using JoinRpg.DataModel.Extensions;
using JoinRpg.Domain;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.DomainTypes.ProjectMetadata;

namespace JoinRpg.DataModel.Mocks.Fakes;

/// <summary>
/// Загрузчик персонажей поверх мока — общий для всех тестовых проектов.
/// </summary>
/// <remarks>
/// Отдаёт ровно то, что отдал бы настоящий репозиторий, и ничего не фильтрует по доступности:
/// это задача доменных правил на стороне вызывающего (см. issue #4766).
/// </remarks>
public sealed class FakeCharacterInfoRepository(MockedProject mock) : ICharacterInfoRepository
{
    /// <summary>
    /// С какой спецификацией был последний запрос — по ней тесты проверяют, что сервис не тащит
    /// лишних персонажей.
    /// </summary>
    public CharacterStatusSpec? RequestedSpec { get; private set; }

    public Task<CharacterInfo?> GetCharacterInfoOrDefault(CharacterIdentification characterId)
        => Task.FromResult(Find(characterId));

    public Task<CharacterInfo?> GetCharacterInfoOrDefault(CharacterIdentification characterId, ProjectInfo projectInfo)
        => Task.FromResult(Find(characterId));

    public Task<IReadOnlyCollection<CharacterInfo>> GetCharacterInfos(IReadOnlyCollection<CharacterIdentification> characterIds)
        => Task.FromResult<IReadOnlyCollection<CharacterInfo>>(
            [.. All().Where(character => characterIds.Contains(character.Id))]);

    public Task<IReadOnlyCollection<CharacterInfo>> GetCharacterInfosByClaims(IReadOnlyCollection<ClaimIdentification> claimIds)
        => Task.FromResult<IReadOnlyCollection<CharacterInfo>>(
            [.. All().Where(character => character.Claims.Any(claim => claimIds.Contains(claim.ClaimId)))]);

    /// <remarks>Поддержан только <see cref="ClaimStatusSpec.Approved"/> (включая CheckedIn — как в БД).</remarks>
    public Task<IReadOnlyCollection<CharacterInfo>> GetCharacterInfosByPlayer(
        ProjectIdentification projectId,
        UserIdentification playerId,
        ClaimStatusSpec claimStatusSpec)
    {
        if (claimStatusSpec != ClaimStatusSpec.Approved)
        {
            throw new NotSupportedException();
        }
        return Task.FromResult<IReadOnlyCollection<CharacterInfo>>(
            [.. All().Where(character => character.Claims.Any(claim => claim.PlayerId == playerId && claim.IsApproved))]);
    }

    public Task<IReadOnlyCollection<CharacterInfo>> GetCharacterInfosByGroups(
        ProjectIdentification projectId,
        IReadOnlyCollection<CharacterGroupIdentification> groupIds,
        CharacterStatusSpec spec = CharacterStatusSpec.Any)
    {
        RequestedSpec = spec;
        return Task.FromResult<IReadOnlyCollection<CharacterInfo>>(
            [.. All(spec).Where(character => character.DirectGroupIds.Any(groupIds.Contains))]);
    }

    public Task<IReadOnlyCollection<CharacterInfo>> GetAllCharacterInfos(
        ProjectIdentification projectId,
        CharacterStatusSpec spec = CharacterStatusSpec.Any)
    {
        RequestedSpec = spec;
        return Task.FromResult<IReadOnlyCollection<CharacterInfo>>([.. All(spec)]);
    }

    public Task<IReadOnlyCollection<CharacterListEntry>> GetCharactersForList(
        ProjectIdentification projectId,
        CharacterStatusSpec spec = CharacterStatusSpec.Any)
    {
        RequestedSpec = spec;
        return Task.FromResult<IReadOnlyCollection<CharacterListEntry>>(
            [.. mock.Project.Characters.Where(character => spec.Matches(character.IsActive)).Select(character => new CharacterListEntry(
                character.GetId(),
                character.CharacterName,
                character.Description?.Contents ?? "",
                character.IsPublic,
                character.IsActive,
                character.ToCharacterTypeInfo(),
                character.GetApprovedClaimIdOrDefault(),
                [.. character.Claims.Where(claim => claim.ClaimStatus.IsActive()).Select(claim => claim.GetPlayerId())]))]);
    }

    public Task<IReadOnlyCollection<CharacterLinkEntry>> GetCharactersForLinks(
        ProjectIdentification projectId,
        IReadOnlyCollection<CharacterIdentification> characterIds,
        IReadOnlyCollection<CharacterGroupIdentification> activeInGroupIds)
        => Task.FromResult<IReadOnlyCollection<CharacterLinkEntry>>(
            [.. mock.Project.Characters
                .Where(character => characterIds.Contains(character.GetId())
                    || (character.IsActive && character.ParentCharacterGroupIds.Any(id => activeInGroupIds.Contains(new CharacterGroupIdentification(projectId, id)))))
                .Select(character => new CharacterLinkEntry(
                    character.GetId(),
                    character.CharacterName,
                    character.IsActive,
                    character.CharacterType,
                    [.. character.ParentCharacterGroupIds.Select(id => new CharacterGroupIdentification(projectId, id))],
                    character.ApprovedClaim?.Player is { } player
                        ? new PlayerContactsEntry(player.ExtractDisplayName(), player.Email, player.Extra?.Vk, player.Extra?.Telegram)
                        : null))]);

    public Task<DateTime?> GetLastUpdatedAt(ProjectIdentification projectId, CharacterStatusSpec spec)
        => Task.FromResult(mock.Project.Characters
            .Where(character => spec.Matches(character.IsActive))
            .Select(character => (DateTime?)character.UpdatedAt)
            .Max());

    private IEnumerable<CharacterInfo> All(CharacterStatusSpec spec = CharacterStatusSpec.Any)
        => mock.Project.Characters.Select(mock.GetCharacterInfo).Where(character => spec.Matches(character.IsActive));

    private CharacterInfo? Find(CharacterIdentification characterId)
        => All().SingleOrDefault(character => character.Id == characterId);
}
