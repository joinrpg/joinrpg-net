using JoinRpg.Data.Interfaces;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.Services.Interfaces;
using JoinRpg.Web.Plots;
using JoinRpg.Web.Plots.Elements;
using JoinRpg.Web.Plots.Folders;

namespace JoinRpg.WebPortal.Managers.Plots;

internal class PlotViewService(IPlotRepository plotRepository, IPlotService plotService) : IPlotClient
{
    public Task DeleteElement(PlotElementIdentification elementId) => plotService.DeleteElement(elementId);

    public async Task<PlotFolderDto[]> GetPlotFoldersList(ProjectIdentification projectId)
    {
        var allFolders = await plotRepository.GetPlotFolderHeaders(projectId);
        return [.. allFolders
            .Select(folder => new PlotFolderDto(folder.Id, folder.MasterTitle))
            .OrderBy(folder => folder.Name)
            ];
    }

    public Task PublishVersion(PublishPlotElementViewModel model) => plotService.PublishElementVersion(model.PlotVersionId, model.SendNotification, model.CommentText);
    public Task UnDeleteElement(PlotElementIdentification elementId) => plotService.UnPublishElement(elementId);

    public async Task UnPublishVersion(PlotVersionIdentification version)
    {
        await plotService.UnPublishElement(version.PlotElementId);
    }
}
