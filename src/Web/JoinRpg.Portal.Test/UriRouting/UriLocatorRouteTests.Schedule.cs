using JoinRpg.Portal.Controllers.Schedule;
using JoinRpg.Web.Schedule;
using static JoinRpg.Portal.Test.UriRouting.LocatorTestIds;

namespace JoinRpg.Portal.Test.UriRouting;

public partial class UriLocatorRouteTests
{
    private static readonly LocatorCase[] ScheduleCases =
    [
        Case<IScheduleUriLocator>(l => l.GetScheduleUri(ProjectId),
            ExpectedEndpoint.ActionOf<ShowScheduleController>(nameof(ShowScheduleController.Index)),
            new { projectId = 1620 }),
        Case<IScheduleUriLocator>(l => l.GetIcalUri(ProjectId),
            ExpectedEndpoint.ActionOf<ShowScheduleController>(nameof(ShowScheduleController.Ical)),
            new { projectId = 1620 }),
        Case<IScheduleUriLocator>(l => l.GetFullScreenUri(ProjectId),
            ExpectedEndpoint.ActionOf<ShowScheduleController>(nameof(ShowScheduleController.FullScreen)),
            new { projectId = 1620 }),
    ];
}
