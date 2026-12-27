using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DomainTypes;
using JoinRpg.XGameApi.Contract;

namespace JoinRpg.Mcp;

/// <summary>
/// Заявка в ответе <c>get_claims</c>.
/// </summary>
/// <remarks>
/// Отдельный тип, а не <see cref="ClaimDetails"/> из x-game-api, по той же причине, что и
/// <see cref="McpCharacterInfo"/>: в контракте есть контакты игрока, а LLM-клиентам их отдавать
/// нельзя (#6664).
/// </remarks>
public sealed class McpClaimInfo
{
    public required ClaimIdentification ClaimId { get; init; }

    public required CharacterIdentification CharacterId { get; init; }

    public required string CharacterName { get; init; }

    public required UserIdentification PlayerUserId { get; init; }

    public required string PlayerDisplayName { get; init; }

    public required ClaimStatusEnum Status { get; init; }

    /// <summary>Заполнено, только если заявку отклонил мастер.</summary>
    public required ClaimDenialReasonEnum? DenialReason { get; init; }

    public required UserIdentification ResponsibleMasterUserId { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public required DateTime? MasterAcceptedAt { get; init; }

    public required DateTime? MasterDeclinedAt { get; init; }

    /// <summary>Когда игрок отозвал заявку.</summary>
    public required DateTime? PlayerDeclinedAt { get; init; }

    /// <summary>Когда игрока зарегистрировали на игре.</summary>
    public required DateTime? CheckedInAt { get; init; }

    public required ProjectDiscussionIdentification CommentDiscussionId { get; init; }

    public required McpFieldValueInfo[] Fields { get; init; }

    public required int FeePaid { get; init; }

    /// <summary>Сколько осталось заплатить; отрицательное — переплата.</summary>
    public required int FeeDue { get; init; }

    public required bool PaidInFull { get; init; }

    internal static McpClaimInfo From(
        ProjectIdentification projectId, IEnumerable<ProjectFieldInfo> projectFields, ClaimDetails claim) => new()
        {
            ClaimId = new ClaimIdentification(projectId, claim.ClaimId),
            CharacterId = new CharacterIdentification(projectId, claim.CharacterId),
            CharacterName = claim.CharacterName,
            PlayerUserId = new UserIdentification(claim.PlayerUserId),
            PlayerDisplayName = claim.PlayerDisplayName,
            Status = claim.Status,
            DenialReason = claim.DenialReason,
            ResponsibleMasterUserId = new UserIdentification(claim.ResponsibleMasterUserId),
            CreatedAt = claim.CreatedAt,
            UpdatedAt = claim.UpdatedAt,
            MasterAcceptedAt = claim.MasterAcceptedAt,
            MasterDeclinedAt = claim.MasterDeclinedAt,
            PlayerDeclinedAt = claim.PlayerDeclinedAt,
            CheckedInAt = claim.CheckedInAt,
            CommentDiscussionId = new ProjectDiscussionIdentification(projectId, claim.CommentDiscussionId),
            Fields = McpFieldValueInfo.FromAll(projectId, projectFields, claim.Fields),
            FeePaid = claim.FeePaid,
            FeeDue = claim.FeeDue,
            PaidInFull = claim.PaidInFull,
        };
}

/// <summary>Ответ <c>search_claims</c>.</summary>
public sealed class McpClaimSearchResult
{
    /// <summary>Сколько заявок подошло всего; отдаются только первые.</summary>
    public required int TotalCount { get; init; }

    public required McpClaimSearchItem[] Claims { get; init; }

    internal static McpClaimSearchResult From(ProjectIdentification projectId, ClaimSearchResult result) => new()
    {
        TotalCount = result.TotalCount,
        Claims = [.. result.Claims.Select(claim => new McpClaimSearchItem
        {
            ClaimId = new ClaimIdentification(projectId, claim.ClaimId),
            CharacterId = new CharacterIdentification(projectId, claim.CharacterId),
            CharacterName = claim.CharacterName,
            PlayerUserId = new UserIdentification(claim.PlayerUserId),
            PlayerDisplayName = claim.PlayerDisplayName,
            Status = claim.Status,
            ResponsibleMasterUserId = new UserIdentification(claim.ResponsibleMasterUserId),
            CreatedAt = claim.CreatedAt,
            UpdatedAt = claim.UpdatedAt,
            CommentDiscussionId = new ProjectDiscussionIdentification(projectId, claim.CommentDiscussionId),
        })],
    };
}

/// <summary>Заявка в ответе <c>search_claims</c>.</summary>
public sealed class McpClaimSearchItem
{
    public required ClaimIdentification ClaimId { get; init; }

    public required CharacterIdentification CharacterId { get; init; }

    public required string CharacterName { get; init; }

    public required UserIdentification PlayerUserId { get; init; }

    public required string PlayerDisplayName { get; init; }

    public required ClaimStatusEnum Status { get; init; }

    public required UserIdentification ResponsibleMasterUserId { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public required ProjectDiscussionIdentification CommentDiscussionId { get; init; }
}
