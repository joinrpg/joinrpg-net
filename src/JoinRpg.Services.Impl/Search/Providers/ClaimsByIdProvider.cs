using System.Data.Entity;
using JoinRpg.Data.Write.Interfaces;
using JoinRpg.DataModel;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.Services.Interfaces.Search;

namespace JoinRpg.Services.Impl.Search.Providers;

internal class ClaimsByIdProvider(IUnitOfWork unitOfWork, IProjectMetadataRepository projectMetadataRepository) : IProjectScopedSearchProvider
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

        var query =
            unitOfWork.GetDbSet<Claim>()
              .Where(claim => claim.ClaimId == idToFind);

        query = query.FilterByProject(projectId, claim => claim.ProjectId);

        var results = await query.ToListAsync();

        var userId = UserIdentification.FromOptional(currentUserId);
        var searchResults = new List<SearchResult>();
        foreach (var claim in results)
        {
            var projectInfo = await projectMetadataRepository.GetProjectMetadata(new ProjectIdentification(claim.ProjectId));
            if (!projectInfo.HasMasterAccess(userId))
            {
                continue;
            }

            searchResults.Add(new SearchResult
            {
                LinkType = LinkType.Claim,
                Name = claim.Character.CharacterName,
                Description = SearchUtils.GetFoundByIdDescription(claim.ClaimId),
                Identification = claim.ClaimId.ToString(),
                ProjectId = claim.ProjectId,
                IsPublic = false,
                IsActive = claim.ClaimStatus.IsActive(),
                IsPerfectMatch = claim.ClaimId == idToFind && matchByIdIsPerfect,
            });
        }

        return searchResults;
    }
}
