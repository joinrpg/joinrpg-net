namespace JoinRpg.DomainTypes.ProjectMetadata;

/// <summary>
/// Проект без учета отношения к проекту для текущего пользователя
/// </summary>
public record ProjectShortInfo(
    ProjectIdentification ProjectId,
    ProjectLifecycleStatus ProjectLifecycleStatus,
    bool PublishPlot,
    ProjectName ProjectName,
    int ActiveClaimsCount,
    IReadOnlyCollection<KogdaIgraGameData>? KiLinks
    )
{
    public bool Active => ProjectLifecycleStatus != ProjectLifecycleStatus.Archived;

    public bool IsAcceptingClaims => ProjectLifecycleStatus == ProjectLifecycleStatus.ActiveClaimsOpen;

    /// <summary>
    /// Привязки к играм, удалённым на КогдаИгре (неактивным). В <see cref="KiLinks"/> не входят.
    /// </summary>
    public IReadOnlyCollection<KogdaIgraGameLink> InactiveKiLinks { get; init; } = [];
}
