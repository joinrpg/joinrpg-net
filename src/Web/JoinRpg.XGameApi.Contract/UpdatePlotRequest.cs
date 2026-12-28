namespace JoinRpg.XGameApi.Contract;

/// <summary>
/// Changes of a plot. Omitted or null properties are left as they are, at least one property is required.
/// </summary>
public class UpdatePlotRequest
{
    /// <summary>
    /// New title. Can not be empty and can not contain #tags: pass them in Tags.
    /// </summary>
    public string? Title { get; set; }

    /// <summary>
    /// New tags, they replace the whole list. Empty array removes all tags.
    /// A tag consists of letters, digits and underscores, no more than 400 of them; leading # is optional.
    /// Tags are saved in lower case, without duplicates.
    /// </summary>
    public string[]? Tags { get; set; }

    /// <summary>
    /// New summary (markdown). Empty string removes it.
    /// </summary>
    public string? Summary { get; set; }

    /// <summary>
    /// New masters' TODO. Empty string removes it.
    /// </summary>
    public string? Todo { get; set; }
}
