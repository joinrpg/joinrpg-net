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
    public static bool TryParseId(ReadOnlySpan<char> value, [MaybeNullWhen(false)] out IProjectEntityId id)
    {
        value = value.Trim();

        if (!value.Contains('('))
        {
            id = null;
            return false;
        }
        if (ProjectIdentification.TryParse(value, null, out var project))
        {
            id = project;
            return true;
        }

        if (MyClaimInProjectIdentification.TryParse(value, null, out var myClaim))
        {
            id = myClaim;
            return true;
        }

        if (ProjectRolesListIdentification.TryParse(value, null, out var prli))
        {
            id = prli;
            return true;
        }

        if (ProjectBadgeTemplateIdentification.TryParse(value, null, out var pbti))
        {
            id = pbti;
            return true;
        }

        if (ProjectMasterIdentification.TryParse(value, null, out var master))
        {
            id = master;
            return true;
        }

        if (PaymentTypeIdentification.TryParse(value, null, out var pt))
        {
            id = pt;
            return true;
        }

        if (ClaimCommentIdentification.TryParse(value, null, out var cci))
        {
            id = cci;
            return true;
        }

        if (ProjectCommentIdentification.TryParse(value, null, out var projectComment))
        {
            id = projectComment;
            return true;
        }

        if (ProjectDiscussionIdentification.TryParse(value, null, out var projectDiscussion))
        {
            id = projectDiscussion;
            return true;
        }

        if (ForumCommentIdentification.TryParse(value, null, out var fci))
        {
            id = fci;
            return true;
        }

        if (ForumThreadIdentification.TryParse(value, null, out var fti))
        {
            id = fti;
            return true;
        }

        if (FinanceOperationIdentification.TryParse(value, null, out var fo))
        {
            id = fo;
            return true;
        }

        if (MoneyTransferIdentification.TryParse(value, null, out var mt))
        {
            id = mt;
            return true;
        }

        if (PlotVersionIdentification.TryParse(value, null, out var pv))
        {
            id = pv;
            return true;
        }

        if (PlotElementIdentification.TryParse(value, null, out var pe))
        {
            id = pe;
            return true;
        }

        if (PlotFolderIdentification.TryParse(value, null, out var pf))
        {
            id = pf;
            return true;
        }

        if (AccommodationRequestIdentification.TryParse(value, null, out var accRequest))
        {
            id = accRequest;
            return true;
        }

        if (AccommodationTypeIdentification.TryParse(value, null, out var accType))
        {
            id = accType;
            return true;
        }

        if (AccommodationInviteIdentification.TryParse(value, null, out var accInvite))
        {
            id = accInvite;
            return true;
        }

        if (AccommodationGroupIdentification.TryParse(value, null, out var accTarget))
        {
            id = accTarget;
            return true;
        }

        if (AccommodationRoomIdentification.TryParse(value, null, out var accRoom))
        {
            id = accRoom;
            return true;
        }

        if (RoomCategoryIdentification.TryParse(value, null, out var roomCategory))
        {
            id = roomCategory;
            return true;
        }

        if (ClaimIdentification.TryParse(value, null, out var claim))
        {
            id = claim;
            return true;
        }

        if (CharacterIdentification.TryParse(value, null, out var character))
        {
            id = character;
            return true;
        }

        if (CharacterGroupIdentification.TryParse(value, null, out var charGroup))
        {
            id = charGroup;
            return true;
        }

        if (ProjectFieldVariantIdentification.TryParse(value, null, out var pfv))
        {
            id = pfv;
            return true;
        }

        if (ProjectFieldIdentification.TryParse(value, null, out var pfi))
        {
            id = pfi;
            return true;
        }

        if (BudgetItemIdentification.TryParse(value, null, out var budgetItem))
        {
            id = budgetItem;
            return true;
        }

        if (BudgetCategoryIdentification.TryParse(value, null, out var budgetCategory))
        {
            id = budgetCategory;
            return true;
        }

        id = null;
        return false;
    }
}
