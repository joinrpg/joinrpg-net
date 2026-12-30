using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Helpers;

namespace JoinRpg.DomainTypes.Characters.Claims;

public class ClaimAlreadyPresentException : JoinRpgBaseException
{
    // Сообщение показывается пользователю как есть (JoinMvcControllerBase.AddModelException).
    // TODO[Localize]
    public ClaimAlreadyPresentException() : base("Вы уже подали заявку на эту роль.") { }
}

public class OnlyOneApprovedClaimException : JoinRpgBaseException
{
    public OnlyOneApprovedClaimException() : base("Approved claim already present for this player, and project allows only one character.") { }
}

public class ClaimTargetIsNotAcceptingClaimsException : JoinRpgBaseException
{
    public ClaimTargetIsNotAcceptingClaimsException() : base("This character or group does not accept claims.") { }
}

public class InsufficientContactsException() : JoinRpgBaseException("Для отправки заявки необходимы контакты");

/// <summary>
/// Операция доступна только игроку, подавшему заявку.
/// </summary>
public class PlayerOnlyException(ClaimIdentification claimId, int? currentUserId)
    : JoinRpgProjectException(claimId.ProjectId, $"Нет доступа к заявке {claimId}, потому что ее отправил не UserId={currentUserId}")
{
    public ClaimIdentification ClaimId { get; } = claimId;
}

public class ClaimWrongStatusException : JoinRpgProjectException
{
    public ClaimWrongStatusException(ClaimIdentification claimId, ClaimStatus currentStatus, IEnumerable<ClaimStatus> possible)
      : base(claimId.ProjectId, $"This operation can be performed only on claims with status {string.Join(", ", possible.Select(s => s.ToString()))}, but current status is {currentStatus}")
    {
        ClaimId = claimId;
    }

    public ClaimWrongStatusException(ClaimIdentification claimId, ClaimStatus currentStatus)
      : base(claimId.ProjectId, $"This operation can not be performed on claim with status = {currentStatus}.")
    {
        ClaimId = claimId;
    }

    public ClaimIdentification ClaimId { get; }
}
