namespace JoinRpg.XGameApi.Contract;

/// <summary>
/// One page of found plot elements
/// </summary>
public class PlotElementSearchResult
{
    /// <summary>
    /// How many elements are found on all pages
    /// </summary>
    public required int TotalCount { get; set; }

    /// <summary>
    /// True if there are more elements after the returned ones.
    /// To read them, pass both ids of the last returned element as afterPlotFolderId and afterPlotElementId.
    /// </summary>
    public required bool HasMore { get; set; }

    /// <summary>
    /// Elements in the order set by masters: plot by plot
    /// </summary>
    public required PlotElementSearchItem[] Elements { get; set; }
}

/// <summary>
/// Found plot element, without the full text
/// </summary>
public class PlotElementSearchItem
{
    /// <summary>
    /// Plot element id
    /// </summary>
    public required int PlotElementId { get; set; }

    /// <summary>
    /// Id of the plot this element belongs to
    /// </summary>
    public required int PlotFolderId { get; set; }

    /// <summary>
    /// Title of the plot this element belongs to
    /// </summary>
    public required string PlotTitle { get; set; }

    /// <summary>
    /// Characters the element is addressed to
    /// </summary>
    public required CharacterReference[] TargetCharacters { get; set; }

    /// <summary>
    /// Groups the element is addressed to
    /// </summary>
    public required GroupHeader[] TargetGroups { get; set; }

    /// <summary>
    /// Element is for masters only. Players do not see it until masters publish the whole game plot to everyone.
    /// </summary>
    public required bool IsMasterOnly { get; set; }

    /// <summary>
    /// Number of the last version of the element. Only this version is searched.
    /// </summary>
    public required int LastVersion { get; set; }

    /// <summary>
    /// Number of the version published to players. Null if not published or for masters only.
    /// </summary>
    public required int? PublishedVersion { get; set; }

    //Need to duplicate here because of swagger limitation
    /// <summary>
    /// Where the fragment is taken from.
    /// 0 = Text,
    /// 1 = Todo
    /// </summary>
    public required PlotFragmentPlaceEnum FragmentPlace { get; set; }

    /// <summary>
    /// Part of the text (markdown) around the first match
    /// </summary>
    public required string Fragment { get; set; }

    /// <summary>
    /// Length of the full text in characters
    /// </summary>
    public required int TextLength { get; set; }
}

/// <summary>
/// Where the fragment is taken from
/// </summary>
public enum PlotFragmentPlaceEnum
{
    /// <summary>
    /// Text of the element
    /// </summary>
    Text,

    /// <summary>
    /// Masters' TODO
    /// </summary>
    Todo,
}
