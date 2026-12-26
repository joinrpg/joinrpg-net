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
    public required int ClaimId { get; init; }

    public required int CharacterId { get; init; }

    public required string CharacterName { get; init; }

    public required int PlayerUserId { get; init; }

    public required string PlayerDisplayName { get; init; }

    public required ClaimStatusEnum Status { get; init; }

    /// <summary>Заполнено, только если заявку отклонил мастер.</summary>
    public required ClaimDenialReasonEnum? DenialReason { get; init; }

    public required int ResponsibleMasterUserId { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public required DateTime? MasterAcceptedAt { get; init; }

    public required DateTime? MasterDeclinedAt { get; init; }

    /// <summary>Когда игрок отозвал заявку.</summary>
    public required DateTime? PlayerDeclinedAt { get; init; }

    /// <summary>Когда игрока зарегистрировали на игре.</summary>
    public required DateTime? CheckedInAt { get; init; }

    public required int CommentDiscussionId { get; init; }

    public required FieldValue[] Fields { get; init; }

    public required int FeePaid { get; init; }

    /// <summary>Сколько осталось заплатить; отрицательное — переплата.</summary>
    public required int FeeDue { get; init; }

    public required bool PaidInFull { get; init; }

    internal static McpClaimInfo From(ClaimDetails claim) => new()
    {
        ClaimId = claim.ClaimId,
        CharacterId = claim.CharacterId,
        CharacterName = claim.CharacterName,
        PlayerUserId = claim.PlayerUserId,
        PlayerDisplayName = claim.PlayerDisplayName,
        Status = claim.Status,
        DenialReason = claim.DenialReason,
        ResponsibleMasterUserId = claim.ResponsibleMasterUserId,
        CreatedAt = claim.CreatedAt,
        UpdatedAt = claim.UpdatedAt,
        MasterAcceptedAt = claim.MasterAcceptedAt,
        MasterDeclinedAt = claim.MasterDeclinedAt,
        PlayerDeclinedAt = claim.PlayerDeclinedAt,
        CheckedInAt = claim.CheckedInAt,
        CommentDiscussionId = claim.CommentDiscussionId,
        Fields = claim.Fields,
        FeePaid = claim.FeePaid,
        FeeDue = claim.FeeDue,
        PaidInFull = claim.PaidInFull,
    };
}
