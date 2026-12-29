
using JoinRpg.Web.Plots.Elements;
using JoinRpg.Web.Plots.Folders;

namespace JoinRpg.Web.Plots;

public interface IPlotClient
{
    Task<PlotFolderDto[]> GetPlotFoldersList(ProjectIdentification projectId);

    /// <summary>Заполненная форма правки сюжета; удалённый сюжет тоже отдаётся — форма его восстанавливает.</summary>
    Task<PlotFolderFormViewModel> GetPlotFolderForEdit(PlotFolderIdentification plotFolderId);

    Task<PlotFolderIdentification> CreatePlotFolder(PlotFolderFormViewModel model);

    /// <summary>Сохраняет сюжет; удалённый при этом восстанавливается.</summary>
    Task UpdatePlotFolder(PlotFolderFormViewModel model);

    /// <summary>Создаёт вводную и, если просили, сразу публикует.</summary>
    Task CreatePlotElement(PlotElementCreateViewModel model);

    /// <summary>
    /// Сохраняет вводную; удалённая при этом восстанавливается. Без права управлять сюжетами у опубликованной меняются только текст и TODO.
    /// </summary>
    Task UpdatePlotElement(PlotElementEditViewModel model);

    Task UnPublishVersion(PlotVersionIdentification version);

    Task PublishVersion(PublishPlotElementViewModel model);

    Task DeleteElement(PlotElementIdentification elementId);
    Task UnDeleteElement(PlotElementIdentification elementId);
}
