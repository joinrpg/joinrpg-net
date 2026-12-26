namespace JoinRpg.XGameApi.Contract;

/// <summary>
/// One page of found plots
/// </summary>
public class PlotSearchResult
{
    /// <summary>
    /// How many plots are found on all pages
    /// </summary>
    public required int TotalCount { get; set; }

    /// <summary>
    /// True if there are more plots after the returned ones.
    /// To read them, pass the id of the last returned plot as afterPlotFolderId.
    /// </summary>
    public required bool HasMore { get; set; }

    /// <summary>
    /// Plots in the order set by masters
    /// </summary>
    public required PlotSearchItem[] Plots { get; set; }
}

/// <summary>
/// Plot in the list
/// </summary>
public class PlotSearchItem
{
    /// <summary>
    /// Plot folder id
    /// </summary>
    public required int PlotFolderId { get; set; }

    /// <summary>
    /// Plot title
    /// </summary>
    public required string Title { get; set; }

    /// <summary>
    /// Beginning of the plot summary (markdown). Null if masters did not write it.
    /// </summary>
    public required string? Summary { get; set; }

    /// <summary>
    /// Summary is longer than returned here
    /// </summary>
    public required bool SummaryTruncated { get; set; }

    /// <summary>
    /// Plot tags
    /// </summary>
    public required string[] Tags { get; set; }

    //Need to duplicate here because of swagger limitation
    /// <summary>
    /// Plot status.
    /// 0 = InWork,
    /// 1 = Completed
    /// </summary>
    public required PlotStatusEnum Status { get; set; }

    /// <summary>
    /// Number of plot elements
    /// </summary>
    public required int ElementsCount { get; set; }
}

/// <summary>
/// Plot status
/// </summary>
public enum PlotStatusEnum
{
    /// <summary>
    /// There is TODO, an incomplete element or no elements at all
    /// </summary>
    InWork,

    /// <summary>
    /// Nothing left to do
    /// </summary>
    Completed,
}

/// <summary>
/// Plot status filter
/// </summary>
public enum PlotStatusFilterEnum
{
    /// <summary>
    /// All plots
    /// </summary>
    Any,

    /// <summary>
    /// There is TODO, an incomplete element or no elements at all
    /// </summary>
    InWork,

    /// <summary>
    /// Nothing left to do
    /// </summary>
    Completed,
}
