using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Characters.Claims.Accommodation;
using JoinRpg.Portal.Controllers;
using JoinRpg.Web.Accommodation;
using static JoinRpg.Portal.Test.UriRouting.LocatorTestIds;

namespace JoinRpg.Portal.Test.UriRouting;

public partial class UriLocatorRouteTests
{
    private static readonly AccommodationTypeIdentification RoomTypeId = new(ProjectId, 58);

    private static readonly LocatorCase[] AccommodationCases =
    [
        Case<IUriLocator<AccommodationTypeIdentification>>(l => l.GetUri(RoomTypeId),
            ExpectedEndpoint.ActionOf<AccommodationTypeController>(nameof(AccommodationTypeController.Index)),
            new { projectId = 1620 }),
        Case<IUriLocator<AccommodationRequestIdentification>>(l => l.GetUri(new AccommodationRequestIdentification(ProjectId, 71)),
            ExpectedEndpoint.ActionOf<AccommodationTypeController>(nameof(AccommodationTypeController.Index)),
            new { projectId = 1620 }),
        Case<IUriLocator<AccommodationRoomIdentification>>(l => l.GetUri(new AccommodationRoomIdentification(ProjectId, 72)),
            ExpectedEndpoint.ActionOf<AccommodationTypeController>(nameof(AccommodationTypeController.Index)),
            new { projectId = 1620 }),
        Case<IUriLocator<RoomCategoryIdentification>>(l => l.GetUri(new RoomCategoryIdentification(ProjectId, 73)),
            ExpectedEndpoint.ActionOf<AccommodationTypeController>(nameof(AccommodationTypeController.Index)),
            new { projectId = 1620 }),
        Case<IUriLocator<AccommodationInviteIdentification>>(l => l.GetUri(new AccommodationInviteIdentification(ProjectId, 74)),
            ExpectedEndpoint.ActionOf<AccommodationTypeController>(nameof(AccommodationTypeController.Index)),
            new { projectId = 1620 }),
        Case<IUriLocator<AccommodationGroupIdentification>>(
            l => l.GetUri(AccommodationGroupIdentification.From(new ClaimIdentification(ProjectId, 4243))),
            ExpectedEndpoint.ActionOf<ClaimController>(nameof(ClaimController.Edit)),
            new { projectId = 1620, claimId = 4243 },
            variant: "одиночная группа — заявка"),
        Case<IUriLocator<AccommodationGroupIdentification>>(
            l => l.GetUri(AccommodationGroupIdentification.From(new AccommodationRequestIdentification(ProjectId, 75))),
            ExpectedEndpoint.ActionOf<AccommodationTypeController>(nameof(AccommodationTypeController.Index)),
            new { projectId = 1620 },
            variant: "сложившаяся группа"),
        Case<IAccommodationUriLocator>(l => l.GetRoomTypesListUri(ProjectId),
            ExpectedEndpoint.ActionOf<AccommodationTypeController>(nameof(AccommodationTypeController.Index)),
            new { projectId = 1620 }),
        Case<IAccommodationUriLocator>(l => l.GetAddRoomTypeUri(ProjectId),
            ExpectedEndpoint.ActionOf<AccommodationTypeController>(nameof(AccommodationTypeController.AddRoomType)),
            new { projectId = 1620 }),
        Case<IAccommodationUriLocator>(l => l.GetEditRoomTypeUri(RoomTypeId),
            ExpectedEndpoint.ActionOf<AccommodationTypeController>(nameof(AccommodationTypeController.EditRoomType)),
            new { projectId = 1620, roomTypeId = 58 }),
        Case<IAccommodationUriLocator>(l => l.GetRoomTypeDetailsUri(RoomTypeId),
            ExpectedEndpoint.ActionOf<AccommodationTypeController>(nameof(AccommodationTypeController.RoomTypeDetails)),
            new { projectId = 1620, roomTypeId = 58 }),
        Case<IAccommodationUriLocator>(l => l.GetAccommodationReportExcelUri(ProjectId),
            ExpectedEndpoint.ActionOf<AccommodationPrintController>(nameof(AccommodationPrintController.MainReport)),
            new { projectId = 1620, export = "xlsx" }),
        Case<IAccommodationUriLocator>(l => l.GetRoomTypeClaimListUri(RoomTypeId),
            ExpectedEndpoint.ActionOf<ClaimListController>(nameof(ClaimListController.ListForRoomType)),
            new { projectId = 1620, roomTypeId = 58 }),
        Case<IAccommodationUriLocator>(l => l.GetClaimsWithoutRoomTypeListUri(ProjectId),
            ExpectedEndpoint.ActionOf<ClaimListController>(nameof(ClaimListController.ListWithoutRoomType)),
            new { projectId = 1620 }),
    ];
}
