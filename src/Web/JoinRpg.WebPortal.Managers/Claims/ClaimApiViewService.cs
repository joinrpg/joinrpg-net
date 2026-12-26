using JoinRpg.Data.Interfaces;
using JoinRpg.Data.Interfaces.Characters;
using JoinRpg.Data.Interfaces.Claims;
using JoinRpg.Domain;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.Interfaces;
using JoinRpg.WebPortal.Managers.Characters;
using JoinRpg.XGameApi.Contract;

namespace JoinRpg.WebPortal.Managers.Claims;

internal class ClaimApiViewService(
    IClaimsRepository claimsRepository,
    IClaimInfoRepository claimInfoRepository,
    IProjectMetadataRepository projectMetadataRepository,
    ICurrentUserAccessor currentUserAccessor
        ) : IClaimApiViewService
{
    // Те же ключевые слова, что у поиска по сайту (ClaimsByIdProvider).
    private static readonly string[] claimIdPrefixes = ["%заявка", "заявка"];

    public async Task<ClaimSearchResult> SearchClaims(ProjectIdentification projectId, ClaimSearchFilter filter)
    {
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(projectId);
        _ = projectInfo.RequestMasterAccess(currentUserAccessor);

        var groupIds = GetGroupWithChildren(projectInfo, filter.CharacterGroupId);

        var claims = await claimsRepository.GetClaimsForSearch(
            projectId,
            ToStatusSpec(filter.Status),
            UserIdentification.FromOptional(filter.ResponsibleMasterUserId));

        // Текст и группы сверяются в памяти: проекция лёгкая, группы персонажа лежат в БД одной
        // строкой, и точно сравнить их в SQL нечем, а отображаемое имя игрока вычисляется.
        var found = claims
            .Where(claim => groupIds is null || claim.CharacterDirectGroupIds.Any(groupIds.Contains))
            .Where(CreateTextFilter(filter.Query))
            .ToArray();

        return new ClaimSearchResult
        {
            TotalCount = found.Length,
            Claims = [.. found
                .OrderByDescending(claim => claim.UpdatedAt)
                .ThenBy(claim => claim.ClaimId.ClaimId)
                .Take(IClaimApiViewService.MaxSearchResults)
                .Select(ToSearchItem)],
        };
    }

    public async Task<IReadOnlyCollection<ClaimDetails>> GetClaimsByIds(ProjectIdentification projectId, IReadOnlyCollection<int> claimIds)
    {
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(projectId);
        _ = projectInfo.RequestMasterAccess(currentUserAccessor);

        ClaimIdentification[] requested = [.. claimIds.Distinct().Select(id => new ClaimIdentification(projectId, id))];

        // GetClaimInfos на отсутствующей заявке бросает, поэтому сначала узнаём, какие есть в проекте.
        var existing = (await claimsRepository.GetClaimHeadersWithPlayer(requested))
            .Select(claim => claim.ClaimId)
            .ToHashSet();

        ClaimIdentification[] found = [.. requested.Where(existing.Contains)];
        var claims = await claimInfoRepository.GetClaimInfos(found);

        return [.. found.Select(claimId => ApiInfoBuilder.ToClaimDetails(claims[claimId], currentUserAccessor))];
    }

    public async Task<ClaimDetails?> GetClaimOrDefault(ClaimIdentification claimId)
    {
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(claimId.ProjectId);
        _ = projectInfo.RequestMasterAccess(currentUserAccessor);

        return await claimInfoRepository.GetClaimInfoOrDefault(claimId) is { } claim
            ? ApiInfoBuilder.ToClaimDetails(claim, currentUserAccessor)
            : null;
    }

    private static HashSet<CharacterGroupIdentification>? GetGroupWithChildren(ProjectInfo projectInfo, int? characterGroupId)
    {
        if (characterGroupId is not { } id)
        {
            return null;
        }

        var group = projectInfo.GroupTree.GetGroupByIdOrDefault(new CharacterGroupIdentification(projectInfo.ProjectId, id))
            ?? throw new JoinRpgEntityNotFoundException(id, "CharacterGroup");
        return [.. group.AllChildGroupsIncludingThis];
    }

    /// <remarks>
    /// ФИО и email в поиске не участвуют намеренно: иначе их можно было бы подобрать, глядя, нашлась
    /// ли заявка (#6664).
    /// </remarks>
    private static Func<ClaimSearchEntry, bool> CreateTextFilter(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return _ => true;
        }

        var text = query.Trim();
        var claimId = ParseClaimId(text);

        return claim =>
            claim.ClaimId.ClaimId == claimId
            || Matches(claim.CharacterName)
            || Matches(claim.PlayerDisplayName)
            || Matches(claim.PlayerExtraNicknames);

        bool Matches(string? value) => value?.Contains(text, StringComparison.OrdinalIgnoreCase) == true;
    }

    private static int? ParseClaimId(string text)
    {
        var prefix = claimIdPrefixes.FirstOrDefault(p => text.StartsWith(p, StringComparison.OrdinalIgnoreCase)) ?? "";
        return int.TryParse(text.AsSpan(prefix.Length), out var id) ? id : null;
    }

    private static ClaimStatusSpec ToStatusSpec(ClaimStatusFilterEnum status) => status switch
    {
        ClaimStatusFilterEnum.Any => ClaimStatusSpec.Any,
        ClaimStatusFilterEnum.Active => ClaimStatusSpec.Active,
        ClaimStatusFilterEnum.Discussion => ClaimStatusSpec.Discussion,
        ClaimStatusFilterEnum.Approved => ClaimStatusSpec.Approved,
        ClaimStatusFilterEnum.OnHold => ClaimStatusSpec.OnHold,
        ClaimStatusFilterEnum.Declined => ClaimStatusSpec.Declined,
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null),
    };

    private static ClaimSearchItem ToSearchItem(ClaimSearchEntry claim) => new()
    {
        ClaimId = claim.ClaimId.ClaimId,
        CharacterId = claim.CharacterId.CharacterId,
        CharacterName = claim.CharacterName,
        PlayerUserId = claim.PlayerId.Value,
        PlayerDisplayName = claim.PlayerDisplayName,
        Status = ApiInfoBuilder.ToApiStatus(claim.Status),
        ResponsibleMasterUserId = claim.ResponsibleMasterId.Value,
        CreatedAt = claim.CreatedAt,
        UpdatedAt = claim.UpdatedAt,
        CommentDiscussionId = claim.CommentDiscussionId.Value,
    };
}
