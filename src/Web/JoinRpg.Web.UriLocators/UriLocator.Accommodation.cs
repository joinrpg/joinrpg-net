using JoinRpg.DomainTypes.Characters.Claims.Accommodation;
using JoinRpg.Web.Accommodation;

namespace JoinRpg.Web.UriLocators;

public sealed partial class UriLocator : IAccommodationUriLocator
{
    Uri IAccommodationUriLocator.GetRoomTypesListUri(ProjectIdentification projectId) => Link($"/{projectId.Value}/rooms");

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
