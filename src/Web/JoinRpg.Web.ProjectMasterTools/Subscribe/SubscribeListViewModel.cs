namespace JoinRpg.Web.ProjectMasterTools.Subscribe;

public class SubscribeListViewModel
{
    public required List<SubscribeListItemViewModel> Items { get; set; }

    public required string[] PaymentTypeNames { get; set; }

    public bool AllowChanges { get; set; }

    public required ProjectIdentification ProjectId { get; set; }
    public required UserIdentification MasterId { get; set; }
}
