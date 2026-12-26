namespace JoinRpg.XGameApi.Contract;

/// <summary>
/// One page of plots with elements addressed to the character or to the group
/// </summary>
public class PlotsForTarget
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
    public required PlotForTarget[] Plots { get; set; }
}

/// <summary>
/// Plot with elements addressed to the character or to the group. Elements for masters only have no addressees.
/// </summary>
public class PlotForTarget : PlotSearchItem
{
    /// <summary>
    /// Elements addressed to the character or to the group, in the order set by masters
    /// </summary>
    public required PlotElementForTarget[] TargetedElements { get; set; }
}

/// <summary>
/// Element addressed to the character or to the group
/// </summary>
public class PlotElementForTarget
{
    /// <summary>
    /// Plot element id
    /// </summary>
    public required int PlotElementId { get; set; }

    //Need to duplicate here because of swagger limitation
    /// <summary>
    /// How the element is addressed.
    /// 0 = Direct,
    /// 1 = ViaGroup
    /// </summary>
    public required PlotTargetRelationEnum Relation { get; set; }

    /// <summary>
    /// Number of the last version of the element
    /// </summary>
    public required int LastVersion { get; set; }

    /// <summary>
    /// Number of the version published to players. Null if not published.
    /// </summary>
    public required int? PublishedVersion { get; set; }
}

/// <summary>
/// How plot element is addressed. If it is addressed in both ways, Direct is used.
/// </summary>
public enum PlotTargetRelationEnum
{
    /// <summary>
    /// Addressed to the requested character or group itself
    /// </summary>
    Direct,

    /// <summary>
    /// Addressed to a group that contains the requested character or group
    /// </summary>
    ViaGroup,
}
