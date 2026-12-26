namespace JoinRpg.Web.Schedule;

public class SchedulePageViewModel
{
    public required ProjectIdentification ProjectId { get; set; }
    public required string DisplayName { get; set; }

    public required IReadOnlyList<TableHeaderViewModel> Rows { get; set; }
    public required IReadOnlyCollection<TableHeaderViewModel> Columns { get; set; }

    public required IReadOnlyList<AppointmentViewModel> Appointments { get; set; }
    public required IReadOnlyList<AppointmentViewModel> NotAllocated { get; set; }
    public required IReadOnlyList<AppointmentViewModel> Intersections { get; set; }
}
