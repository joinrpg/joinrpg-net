namespace JoinRpg.XGameApi.Contract;

/// <summary>
/// Which version of which plot element to return
/// </summary>
public class PlotElementRequest
{
    /// <summary>
    /// Id of the plot this element belongs to
    /// </summary>
    public required int PlotFolderId { get; set; }

    /// <summary>
    /// Plot element id
    /// </summary>
    public required int PlotElementId { get; set; }

    /// <summary>
    /// Version number. Null means the last version.
    /// </summary>
    public int? Version { get; set; }
}
