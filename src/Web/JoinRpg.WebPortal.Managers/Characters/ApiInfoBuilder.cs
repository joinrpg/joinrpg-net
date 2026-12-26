using JoinRpg.Domain.Access;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.DomainTypes.Characters.Claims.Finances;
using JoinRpg.DomainTypes.Users;
using JoinRpg.Interfaces;
using JoinRpg.Web.ProjectCommon;
using JoinRpg.XGameApi.Contract;

namespace JoinRpg.WebPortal.Managers.Characters;

public class ApiInfoBuilder
{
    public static GroupHeader[] ToGroupHeaders(
    IReadOnlyCollection<CharacterGroupInfo> characterDirectGroups)
    {
        return [.. characterDirectGroups.Where(group => group.IsActive && !group.IsSpecial)
            .Select(
                group => new GroupHeader
                {
                    CharacterGroupId = group.Id.CharacterGroupId,
                    CharacterGroupName = group.Name,
                })
            .OrderBy(group => group.CharacterGroupId)];
    }

    /// <summary>
    /// Сведения об игроке поверх утверждённой заявки (ADR021): профиль игрока приходит внутри
    /// <see cref="ClaimInfo"/>, загруженный пачкой через <c>IClaimInfoRepository</c>.
    /// </summary>
    public static CharacterPlayerInfo CreatePlayerInfo(ClaimInfo claim)
        => new(
            claim.Claim.PlayerId.Value,
            claim.ClaimInCharacter.CalculateBalance().FeeDue <= 0,
            claim.Player.DisplayName.DisplayName,
            claim.Player.UserFullName.SurName?.Value,
            claim.Player.UserFullName.BornName?.Value,
            claim.Player.UserFullName.FatherName?.Value,
            ToPlayerContacts(claim.Player));

    public static PlayerContacts ToPlayerContacts(UserInfo player)
    {
        return new PlayerContacts(player.Email, player.PhoneNumber,
                                                // Контракт PlayerContacts обещает отдавать только
                                                // подтверждённый VK — как и версия для User.
                                                player.Social.Vk is { IsVerified: true } vk ? $"id{vk.Id}" : null,
                                                player.Social.Telegram?.PrettyName?.Value,
                                                player.Social.Telegram is { IsVerified: true } tg ? tg.ChatId?.Value : null);
    }

    /// <summary>
    /// Статус заявки во внешнем контракте. Отображение явное, а не приведением по числу:
    /// доменный enum и enum контракта живут отдельно, и перестановка в одном не должна молча
    /// менять смысл в другом.
    /// </summary>
    public static ClaimStatusEnum ToApiStatus(ClaimStatus status) => status switch
    {
        ClaimStatus.AddedByUser => ClaimStatusEnum.AddedByUser,
        ClaimStatus.AddedByMaster => ClaimStatusEnum.AddedByMaster,
        ClaimStatus.Approved => ClaimStatusEnum.Approved,
        ClaimStatus.DeclinedByUser => ClaimStatusEnum.DeclinedByUser,
        ClaimStatus.DeclinedByMaster => ClaimStatusEnum.DeclinedByMaster,
        ClaimStatus.Discussed => ClaimStatusEnum.Discussed,
        ClaimStatus.OnHold => ClaimStatusEnum.OnHold,
        ClaimStatus.CheckedIn => ClaimStatusEnum.CheckedIn,
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null),
    };

    /// <summary>Причина отказа во внешнем контракте. Отображение явное — см. <see cref="ToApiStatus"/>.</summary>
    public static ClaimDenialReasonEnum ToApiDenialReason(ClaimDenialReason reason) => reason switch
    {
        ClaimDenialReason.Unavailable => ClaimDenialReasonEnum.Unavailable,
        ClaimDenialReason.Refused => ClaimDenialReasonEnum.Refused,
        ClaimDenialReason.NotRespond => ClaimDenialReasonEnum.NotRespond,
        ClaimDenialReason.Removed => ClaimDenialReasonEnum.Removed,
        ClaimDenialReason.NotSuitable => ClaimDenialReasonEnum.NotSuitable,
        ClaimDenialReason.NotImplementable => ClaimDenialReasonEnum.NotImplementable,
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, null),
    };

    /// <summary>Все заявки персонажа, в том числе отклонённые и отозванные.</summary>
    public static CharacterClaimHeader[] ToClaimHeaders(IReadOnlyCollection<CharacterClaimInfo> claims)
        => [.. claims
            .OrderBy(claim => claim.ClaimId.ClaimId)
            .Select(claim => new CharacterClaimHeader
            {
                ClaimId = claim.ClaimId.ClaimId,
                Status = ToApiStatus(claim.Status),
                CommentDiscussionId = claim.CommentDiscussionId.Value,
            })];

    /// <summary>Подробности заявки глазами пользователя: поля и причина отказа — по его правам.</summary>
    public static ClaimDetails ToClaimDetails(ClaimInfo claimInfo, ICurrentUserAccessor currentUserAccessor)
    {
        var claim = claimInfo.Claim;
        var access = AccessArgumentsFactory.Create(claimInfo, currentUserAccessor.UserIdentificationOrDefault);
        var balance = claimInfo.ClaimInCharacter.CalculateBalance();

        return new ClaimDetails(
            claimInfo.ClaimId.ClaimId,
            claimInfo.Character.Id.CharacterId,
            ToPlayerContacts(claimInfo.Player),
            ToApiStatus(claim.Status))
        {
            CharacterName = claimInfo.Character.CharacterName,
            PlayerUserId = claim.PlayerId.Value,
            PlayerDisplayName = claimInfo.Player.DisplayName.DisplayName,
            ResponsibleMasterUserId = claim.ResponsibleMasterId.Value,
            CreatedAt = claim.CreateDate,
            UpdatedAt = claim.LastUpdateDateTime,
            CommentDiscussionId = claim.CommentDiscussionId.Value,
            DenialReason = access.CanViewDenialStatus && claim.DenialStatus is { } reason ? ToApiDenialReason(reason) : null,
            MasterAcceptedAt = claim.MasterAcceptedDate,
            MasterDeclinedAt = claim.MasterDeclinedDate,
            PlayerDeclinedAt = claim.PlayerDeclinedDate,
            CheckedInAt = claim.CheckInDate,
            Fields = [.. claimInfo.ClaimInCharacter.GetFieldLayers(access).GetSortedFieldsForView().Select(ToFieldValue)],
            FeePaid = balance.FeePaid,
            FeeDue = balance.FeeDue,
            PaidInFull = balance.IsPaid,
        };
    }

    /// <summary>
    /// Во внешнем контракте нет шаблонов и горячих вакансий. Шаблон и горячая вакансия
    /// уходят как <see cref="CharacterBusyStatus.NoClaims"/>: на них можно подать заявку,
    /// а новое значение в контракте сломало бы клиентов со строгой десериализацией.
    /// </summary>
    public static CharacterBusyStatus ToBusyStatus(CharacterBusyStatusView status) => status switch
    {
        CharacterBusyStatusView.HasPlayer => CharacterBusyStatus.HasPlayer,
        CharacterBusyStatusView.Discussed => CharacterBusyStatus.Discussed,
        CharacterBusyStatusView.Npc => CharacterBusyStatus.Npc,
        CharacterBusyStatusView.Vacancy
            or CharacterBusyStatusView.HotVacancy
            or CharacterBusyStatusView.Slot
            or CharacterBusyStatusView.HotSlot
            or CharacterBusyStatusView.Unknown => CharacterBusyStatus.NoClaims,
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null),
    };

    /// <summary>Тип персонажа во внешнем контракте. Отображение явное — см. <see cref="ToApiStatus"/>.</summary>
    public static CharacterTypeApi ToApiCharacterType(CharacterType type) => type switch
    {
        CharacterType.Player => CharacterTypeApi.Player,
        CharacterType.NonPlayer => CharacterTypeApi.NonPlayer,
        CharacterType.Slot => CharacterTypeApi.Slot,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
    };

    /// <summary>Видимость персонажа во внешнем контракте. Отображение явное — см. <see cref="ToApiStatus"/>.</summary>
    public static CharacterVisibilityApi ToApiCharacterVisibility(CharacterVisibility visibility) => visibility switch
    {
        CharacterVisibility.Public => CharacterVisibilityApi.Public,
        CharacterVisibility.PlayerHidden => CharacterVisibilityApi.PlayerHidden,
        CharacterVisibility.Private => CharacterVisibilityApi.Private,
        _ => throw new ArgumentOutOfRangeException(nameof(visibility), visibility, null),
    };

    public static FieldValue ToFieldValue(FieldWithValue field)
    {
        return new FieldValue
        {
            ProjectFieldId = field.Field.Id.ProjectFieldId,
            Value = field.Value,
            DisplayString = field.DisplayString,
        };
    }
}
