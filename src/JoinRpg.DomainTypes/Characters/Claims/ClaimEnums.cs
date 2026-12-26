namespace JoinRpg.DomainTypes.Characters.Claims;

public enum ClaimStatus
{
    AddedByUser,
    AddedByMaster,
    Approved,
    DeclinedByUser,
    DeclinedByMaster,
    Discussed,
    OnHold,
    CheckedIn,
}


public enum ClaimDenialReason
{
    Unavailable,
    Refused,
    NotRespond,
    Removed,
    NotSuitable,
    NotImplementable,
}


public enum AddClaimForbideReason
{
    ProjectNotActive,
    ProjectClaimsClosed,
    SlotsExhausted,
    Npc,
    Busy,
    AlreadySent,
    OnlyOneCharacter,
    ApprovedClaimMovedToSlot,
    CheckedInClaimCantBeMoved,
    CharacterInactive,
    RealNameMissing,
    PhoneMissing,
    TelegramMissing,
    VkontakteMissing,
    PassportMissing,
    RegistrationAddressMissing,
    /// <summary>Проект заблокирован на время восстановления данных (ADR023).</summary>
    ProjectBlocked,
    BirthDateMissing,
    /// <summary>Игрок не может заявиться сам — только мастер приглашает или переносит заявку (#3303).</summary>
    ByInvitationOnly,
}

// Более широкий вариант статуса, подразумевает комбинацию нескольких статусов.
public enum ClaimStatusSpec
{
    Any,
    Active,
    InActive,
    Discussion,
    OnHold, Approved,
    ReadyForCheckIn,
    CheckedIn,
    ActiveOrOnHold,
    /// <summary>Отклонённые мастером и отозванные игроком — в отличие от <see cref="InActive"/>, без листа ожидания.</summary>
    Declined,
}
