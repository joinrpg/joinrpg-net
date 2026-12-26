namespace JoinRpg.Web.Plots.Elements;

/// <param name="IsMasterOnly">
/// Мастерский текст: игрокам его не публикуют, «опубликованная» версия означает лишь, что текст готов.
/// </param>
public record PlotElementControlsViewModel(
    PlotVersionIdentification? PublishedVersion,
    bool HasEditAccess,
    PlotStatus PlotStatus,
    PlotElementIdentification PlotElementId,
    PlotVersionIdentification CurrentVersion,
    bool CouldBePublished,
    bool IsMasterOnly)
{
}
