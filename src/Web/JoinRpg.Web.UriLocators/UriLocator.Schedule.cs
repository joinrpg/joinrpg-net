using JoinRpg.Web.Schedule;

namespace JoinRpg.Web.UriLocators;

public sealed partial class UriLocator : IScheduleUriLocator
{
    Uri IScheduleUriLocator.GetScheduleUri(ProjectIdentification projectId) => Link($"/{projectId.Value}/schedule");

    Uri IScheduleUriLocator.GetIcalUri(ProjectIdentification projectId) => Link($"/{projectId.Value}/schedule/ical");

    Uri IScheduleUriLocator.GetFullScreenUri(ProjectIdentification projectId) => Link($"/{projectId.Value}/schedule/full");
}
