using JoinRpg.Data.Interfaces.Characters;
using JoinRpg.Services.Interfaces.Search;

namespace JoinRpg.Services.Impl.Search.Providers;

internal class ClaimsByIdProvider(
    IProjectMetadataRepository projectMetadataRepository,
    IClaimInfoRepository claimInfoRepository) : IProjectScopedSearchProvider
{
    //keep longer strings first to please Regexp
    private static readonly string[] keysForPerfectMath = ["%заявка", "заявка",];

    public LinkType LinkType => LinkType.Claim;

    public async Task<IReadOnlyCollection<SearchResult>> SearchAsync(int? currentUserId, string searchString, ProjectIdentification? projectId)
    {
        (var idToFind, var matchByIdIsPerfect) = SearchKeywordsResolver.TryGetId(searchString, keysForPerfectMath);

        if (idToFind == null)
        {
            //Only search by Id is valid for claims
            return [];
        }

        // Проект передан — в базу за ним не ходим; чужую заявку отсеет загрузка ниже.
        var claimId = projectId is null
            ? await claimInfoRepository.GetClaimIdOrDefault(idToFind.Value)
            : new ClaimIdentification(projectId, idToFind.Value);

        if (claimId is null)
        {
            return [];
        }

        var projectInfo = await projectMetadataRepository.GetProjectMetadata(claimId.ProjectId);
        if (!projectInfo.HasMasterAccess(UserIdentification.FromOptional(currentUserId)))
        {
            return [];
        }

        if (await claimInfoRepository.GetClaimInCharacterOrDefault(claimId) is not { } claimInfo)
        {
            return [];
        }

        return
        [
            new SearchResult
            {
                LinkType = LinkType.Claim,
                Name = claimInfo.Character.CharacterName,
                Description = SearchUtils.GetFoundByIdDescription(claimId.ClaimId),
                Identification = claimId.ClaimId.ToString(),
                ProjectId = claimId.ProjectId,
                IsPublic = false,
                IsActive = claimInfo.Claim.IsActive,
                IsPerfectMatch = matchByIdIsPerfect,
            },
        ];
    }
}
