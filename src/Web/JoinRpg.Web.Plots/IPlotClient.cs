
using JoinRpg.Web.Plots.Elements;
using JoinRpg.Web.Plots.Folders;

namespace JoinRpg.Web.Plots;

public interface IPlotClient
{
    Task<PlotFolderDto[]> GetPlotFoldersList(ProjectIdentification projectId);

    Task<PlotFolderIdentification> CreatePlotFolder(PlotFolderFormViewModel model);

    /// <summary>Сохраняет сюжет; удалённый при этом восстанавливается.</summary>
    Task UpdatePlotFolder(PlotFolderFormViewModel model);

    Task UnPublishVersion(PlotVersionIdentification version);

    Task PublishVersion(PublishPlotElementViewModel model);

    Task DeleteElement(PlotElementIdentification elementId);
    Task UnDeleteElement(PlotElementIdentification elementId);
}
