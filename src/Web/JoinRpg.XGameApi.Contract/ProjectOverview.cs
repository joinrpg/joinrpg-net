namespace JoinRpg.XGameApi.Contract;

/// <summary>
/// Полная картина проекта для LLM (ADR012): поля, варианты значений и дерево групп персонажей,
/// включая спецгруппы полей/вариантов — по ним строится <c>list_characters</c> по группе
/// («кто относится к партии синих» — это группа варианта, а не фильтрация всех персонажей).
/// </summary>
public class ProjectOverview
{
    public int ProjectId { get; set; }

    public required string ProjectName { get; set; }

    public required IEnumerable<ProjectFieldInfo> Fields { get; set; }

    public required IEnumerable<ProjectOverviewGroup> Groups { get; set; }
}

/// <summary>
/// Character group in the project hierarchy
/// </summary>
public class ProjectOverviewGroup
{
    /// <summary>
    /// Id
    /// </summary>
    public int CharacterGroupId { get; set; }

    /// <summary>
    /// Name
    /// </summary>
    public required string CharacterGroupName { get; set; }

    /// <summary>
    /// Ids of direct parent groups, there may be several. Deleted parents are omitted.
    /// Empty for the root group and for a group with all its parents deleted.
    /// </summary>
    public required IReadOnlyCollection<int> DirectParentGroupIds { get; set; }

    /// <summary>
    /// Special group of a field or a field variant. A character gets into it only by the field value
    /// and cannot be added to it directly.
    /// </summary>
    public bool IsSpecial { get; set; }
}
