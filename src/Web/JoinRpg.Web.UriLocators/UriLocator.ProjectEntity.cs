using System.Diagnostics.CodeAnalysis;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DomainTypes.Characters.Claims.Accommodation;
using JoinRpg.DomainTypes.Claims;
using JoinRpg.DomainTypes.Finances;
using JoinRpg.DomainTypes.Forums;
using JoinRpg.DomainTypes.Interfaces;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.DomainTypes.ProjectMetadata.Badges;
using JoinRpg.DomainTypes.ProjectMetadata.Payments;

namespace JoinRpg.Web.UriLocators;

public sealed partial class UriLocator : IUriLocator<IProjectEntityId>
{
    // Ссылка на объект, тип которого заранее не известен (ADR036 §7). Типы перечислены явно, а не рефлексией:
    // класс работает и в WASM, где её ломает обрезка сборок. Что не забыт ни один тип, проверяет UriLocatorTest.
    Uri IUriLocator<IProjectEntityId>.GetUri(IProjectEntityId target) => target switch
    {
        ProjectIdentification id => UriOf(this, id),
        MyClaimInProjectIdentification id => UriOf(this, id),
        ProjectRolesListIdentification id => UriOf(this, id),
        ProjectBadgeTemplateIdentification id => UriOf(this, id),
        ProjectMasterIdentification id => UriOf(this, id),
        PaymentTypeIdentification id => UriOf(this, id),
        ClaimIdentification id => UriOf(this, id),
        ClaimCommentIdentification id => UriOf(this, id),
        ProjectCommentIdentification id => UriOf(this, id),
        ProjectDiscussionIdentification id => UriOf(this, id),
        ForumCommentIdentification id => UriOf(this, id),
        ForumThreadIdentification id => UriOf(this, id),
        FinanceOperationIdentification id => UriOf(this, id),
        MoneyTransferIdentification id => UriOf(this, id),
        BudgetItemIdentification id => UriOf(this, id),
        BudgetCategoryIdentification id => UriOf(this, id),
        PlotFolderIdentification id => UriOf(this, id),
        PlotElementIdentification id => UriOf(this, id),
        PlotVersionIdentification id => UriOf(this, id),
        AccommodationTypeIdentification id => UriOf(this, id),
        AccommodationRequestIdentification id => UriOf(this, id),
        AccommodationInviteIdentification id => UriOf(this, id),
        AccommodationGroupIdentification id => UriOf(this, id),
        AccommodationRoomIdentification id => UriOf(this, id),
        RoomCategoryIdentification id => UriOf(this, id),
        CharacterIdentification id => UriOf(this, id),
        CharacterGroupIdentification id => UriOf(this, id),
        ProjectFieldIdentification id => UriOf(this, id),
        ProjectFieldVariantIdentification id => UriOf(this, id),
        _ => throw new ArgumentOutOfRangeException(nameof(target), target, $"Нет локатора для {target.GetType().Name}"),
    };

    // Локатор — параметром: так отсутствие IUriLocator<T> у типа не даст собраться.
    [SuppressMessage("Performance", "CA1859", Justification = "С конкретным типом параметра эта проверка пропадёт")]
    private static Uri UriOf<T>(IUriLocator<T> locator, T id) => locator.GetUri(id);
}
