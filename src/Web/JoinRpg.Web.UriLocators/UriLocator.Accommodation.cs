using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DomainTypes.Characters.Claims.Accommodation;
using JoinRpg.Web.Accommodation;

namespace JoinRpg.Web.UriLocators;

public sealed partial class UriLocator :
    IAccommodationUriLocator,
    IUriLocator<AccommodationTypeIdentification>,
    IUriLocator<AccommodationRequestIdentification>,
    IUriLocator<AccommodationRoomIdentification>,
    IUriLocator<RoomCategoryIdentification>,
    IUriLocator<AccommodationInviteIdentification>,
    IUriLocator<AccommodationGroupIdentification>
{
    private Uri RoomTypesList(ProjectIdentification projectId) => Link($"/{projectId.Value}/rooms");

    Uri IAccommodationUriLocator.GetRoomTypesListUri(ProjectIdentification projectId) => RoomTypesList(projectId);

    // Отдельной страницы у заявки на проживание, комнаты, категории и приглашения нет — ведём на список
    // типов проживания проекта.
    Uri IUriLocator<AccommodationTypeIdentification>.GetUri(AccommodationTypeIdentification target) => RoomTypesList(target.ProjectId);

    Uri IUriLocator<AccommodationRequestIdentification>.GetUri(AccommodationRequestIdentification target) => RoomTypesList(target.ProjectId);

    Uri IUriLocator<AccommodationRoomIdentification>.GetUri(AccommodationRoomIdentification target) => RoomTypesList(target.ProjectId);

    Uri IUriLocator<RoomCategoryIdentification>.GetUri(RoomCategoryIdentification target) => RoomTypesList(target.ProjectId);

    Uri IUriLocator<AccommodationInviteIdentification>.GetUri(AccommodationInviteIdentification target) => RoomTypesList(target.ProjectId);

    // Одиночная группа — это заявка игрока, ведём на неё; сложившаяся — на список типов проживания.
    Uri IUriLocator<AccommodationGroupIdentification>.GetUri(AccommodationGroupIdentification target) => target.AsClaimId() switch
    {
        { } claimId => ((IUriLocator<ClaimIdentification>)this).GetUri(claimId),
        null => RoomTypesList(target.ProjectId),
    };

    Uri IAccommodationUriLocator.GetAddRoomTypeUri(ProjectIdentification projectId) => Link($"/{projectId.Value}/rooms/addroomtype");

    Uri IAccommodationUriLocator.GetEditRoomTypeUri(AccommodationTypeIdentification roomTypeId)
        => Link($"/{roomTypeId.ProjectId.Value}/rooms/{roomTypeId.AccommodationTypeId}/edit");

    Uri IAccommodationUriLocator.GetRoomTypeDetailsUri(AccommodationTypeIdentification roomTypeId)
        => Link($"/{roomTypeId.ProjectId.Value}/rooms/{roomTypeId.AccommodationTypeId}/details");

    Uri IAccommodationUriLocator.GetAccommodationReportExcelUri(ProjectIdentification projectId)
        => Link($"/{projectId.Value}/rooms/report?export=xlsx");

    Uri IAccommodationUriLocator.GetRoomTypeClaimListUri(AccommodationTypeIdentification roomTypeId)
        => Link($"/{roomTypeId.ProjectId.Value}/claims/by-roomtype/{roomTypeId.AccommodationTypeId}");

    Uri IAccommodationUriLocator.GetClaimsWithoutRoomTypeListUri(ProjectIdentification projectId)
        => Link($"/{projectId.Value}/claims/without-roomtype");
}
