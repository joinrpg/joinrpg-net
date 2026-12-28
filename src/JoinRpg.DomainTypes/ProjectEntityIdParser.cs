using System.Diagnostics.CodeAnalysis;
using JoinRpg.DomainTypes.Characters.Claims.Accommodation;
using JoinRpg.DomainTypes.Claims;
using JoinRpg.DomainTypes.Finances;
using JoinRpg.DomainTypes.Forums;
using JoinRpg.DomainTypes.Interfaces;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.DomainTypes.ProjectMetadata.Badges;
using JoinRpg.DomainTypes.ProjectMetadata.Payments;

namespace JoinRpg.DomainTypes;

public static class ProjectEntityIdParser
{
    /// <param name="value">Id с префиксом типа: <c>ClaimId(1-2)</c>.</param>
    /// <param name="id">Id того типа, который назван в префиксе.</param>
    /// <param name="strict">
    /// Принимать только строку, которую даёт <c>ToString()</c> id, — без пробелов по краям и других вариантов
    /// префикса (<see cref="ITypedEntityId{TSelf}.TryParseExact"/>).
    /// </param>
    public static bool TryParseId(ReadOnlySpan<char> value, [MaybeNullWhen(false)] out IProjectEntityId id, bool strict = false)
    {
        if (!strict)
        {
            value = value.Trim();
        }

        if (!value.Contains('('))
        {
            id = null;
            return false;
        }

        return TryParse<ProjectIdentification>(value, strict, out id)
            || TryParse<MyClaimInProjectIdentification>(value, strict, out id)
            || TryParse<ProjectRolesListIdentification>(value, strict, out id)
            || TryParse<ProjectBadgeTemplateIdentification>(value, strict, out id)
            || TryParse<ProjectMasterIdentification>(value, strict, out id)
            || TryParse<PaymentTypeIdentification>(value, strict, out id)
            || TryParse<ClaimCommentIdentification>(value, strict, out id)
            || TryParse<ProjectCommentIdentification>(value, strict, out id)
            || TryParse<ProjectDiscussionIdentification>(value, strict, out id)
            || TryParse<ForumCommentIdentification>(value, strict, out id)
            || TryParse<ForumThreadIdentification>(value, strict, out id)
            || TryParse<FinanceOperationIdentification>(value, strict, out id)
            || TryParse<MoneyTransferIdentification>(value, strict, out id)
            || TryParse<PlotVersionIdentification>(value, strict, out id)
            || TryParse<PlotElementIdentification>(value, strict, out id)
            || TryParse<PlotFolderIdentification>(value, strict, out id)
            || TryParse<AccommodationRequestIdentification>(value, strict, out id)
            || TryParse<AccommodationTypeIdentification>(value, strict, out id)
            || TryParse<AccommodationInviteIdentification>(value, strict, out id)
            || TryParse<AccommodationGroupIdentification>(value, strict, out id)
            || TryParse<AccommodationRoomIdentification>(value, strict, out id)
            || TryParse<RoomCategoryIdentification>(value, strict, out id)
            || TryParse<ClaimIdentification>(value, strict, out id)
            || TryParse<CharacterIdentification>(value, strict, out id)
            || TryParse<CharacterGroupIdentification>(value, strict, out id)
            || TryParse<ProjectFieldVariantIdentification>(value, strict, out id)
            || TryParse<ProjectFieldIdentification>(value, strict, out id)
            || TryParse<BudgetItemIdentification>(value, strict, out id)
            || TryParse<BudgetCategoryIdentification>(value, strict, out id);
    }

    private static bool TryParse<TId>(ReadOnlySpan<char> value, bool strict, [MaybeNullWhen(false)] out IProjectEntityId id)
        where TId : class, ITypedEntityId<TId>, IProjectEntityId
    {
        var parsed = strict ? TId.TryParseExact(value, out var result) : TId.TryParse(value, null, out result);
        id = result;
        return parsed;
    }
}
