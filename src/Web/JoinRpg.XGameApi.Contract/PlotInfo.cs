namespace JoinRpg.XGameApi.Contract;

/// <summary>
/// Plot with its elements
/// </summary>
public class PlotInfo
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
    /// Plot summary (markdown). Null if masters did not write it.
    /// </summary>
    public required string? Summary { get; set; }

    /// <summary>
    /// Masters' TODO. Null if there is none.
    /// </summary>
    public required string? Todo { get; set; }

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
    /// Characters and groups mentioned in the summary. Null if there are none.
    /// </summary>
    public required PlotMentions? Mentions { get; set; }

    /// <summary>
    /// Last versions of plot elements, in the order set by masters
    /// </summary>
    public required PlotElementInfo[] Elements { get; set; }
}

/// <summary>
/// One version of a plot element
/// </summary>
public class PlotElementInfo
{
    /// <summary>
    /// Plot element id
    /// </summary>
    public required int PlotElementId { get; set; }

    /// <summary>
    /// Plot folder id
    /// </summary>
    public required int PlotFolderId { get; set; }

    /// <summary>
    /// Plot title
    /// </summary>
    public required string PlotTitle { get; set; }

    //Need to duplicate here because of swagger limitation
    /// <summary>
    /// Element type.
    /// 0 = RegularPlot,
    /// 1 = Handout,
    /// 2 = RoleGrid
    /// </summary>
    public required PlotElementTypeEnum ElementType { get; set; }

    /// <summary>
    /// Characters this element is addressed to
    /// </summary>
    public required CharacterReference[] TargetCharacters { get; set; }

    /// <summary>
    /// Groups this element is addressed to
    /// </summary>
    public required GroupHeader[] TargetGroups { get; set; }

    /// <summary>
    /// Element is for masters only. Players do not see it until masters publish the whole game plot to everyone.
    /// </summary>
    public required bool IsMasterOnly { get; set; }

    /// <summary>
    /// Masters marked this element as completed
    /// </summary>
    public required bool IsCompleted { get; set; }

    /// <summary>
    /// Number of the last version. Versions are numbered from 0.
    /// </summary>
    public required int LastVersion { get; set; }

    /// <summary>
    /// Number of the version published to players. Null if not published or for masters only.
    /// </summary>
    public required int? PublishedVersion { get; set; }

    /// <summary>
    /// Number of the returned version. Text, TODO, date and author belong to it.
    /// </summary>
    public required int Version { get; set; }

    /// <summary>
    /// Text (markdown). Null if empty.
    /// </summary>
    public required string? Text { get; set; }

    /// <summary>
    /// Masters' TODO. Null if there is none.
    /// </summary>
    public required string? Todo { get; set; }

    /// <summary>
    /// When this version was saved (UTC)
    /// </summary>
    public required DateTime ModifiedAt { get; set; }

    /// <summary>
    /// Who saved this version. Null if unknown.
    /// </summary>
    public required PlotVersionAuthor? ModifiedBy { get; set; }

    /// <summary>
    /// Characters and groups mentioned in the text. Null if there are none.
    /// </summary>
    public required PlotMentions? Mentions { get; set; }

    /// <summary>
    /// Id of the role grid, only for RoleGrid
    /// </summary>
    public required int? RoleGridId { get; set; }

    /// <summary>
    /// Name of the role grid, only for RoleGrid. Null if the grid was deleted.
    /// </summary>
    public required string? RoleGridName { get; set; }
}

/// <summary>
/// Character id and name
/// </summary>
public class CharacterReference
{
    /// <summary>
    /// Character id
    /// </summary>
    public required int CharacterId { get; set; }

    /// <summary>
    /// Character name
    /// </summary>
    public required string CharacterName { get; set; }
}

/// <summary>
/// Who saved the version
/// </summary>
public class PlotVersionAuthor
{
    /// <summary>
    /// User id
    /// </summary>
    public required int UserId { get; set; }

    /// <summary>
    /// Display name: nickname or, if it is not set, the part of email before "@". Never a full name.
    /// </summary>
    public required string DisplayName { get; set; }
}

/// <summary>
/// Characters and groups mentioned in a text by directives like %персонаж12 or %группа45
/// </summary>
public class PlotMentions
{
    /// <summary>
    /// Characters
    /// </summary>
    public required CharacterReference[] Characters { get; set; }

    /// <summary>
    /// Character groups
    /// </summary>
    public required GroupHeader[] Groups { get; set; }
}

/// <summary>
/// Type of plot element
/// </summary>
public enum PlotElementTypeEnum
{
    /// <summary>
    /// Text for players
    /// </summary>
    RegularPlot,

    /// <summary>
    /// Handout
    /// </summary>
    Handout,

    /// <summary>
    /// Role grid instead of text
    /// </summary>
    RoleGrid,
}
