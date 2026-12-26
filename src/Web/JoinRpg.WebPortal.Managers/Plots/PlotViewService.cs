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

    // TODO из формы может прийти null (webapi, пустое поле) — это то же, что пустой TODO.
    public Task<PlotFolderIdentification> CreatePlotFolder(PlotFolderFormViewModel model)
        => plotService.CreatePlotFolder(model.ProjectId, model.PlotFolderTitleAndTags, model.TodoField ?? "", model.Summary);

    public Task UpdatePlotFolder(PlotFolderFormViewModel model)
    {
        ArgumentNullException.ThrowIfNull(model.PlotFolderId);
        return plotService.EditPlotFolder(model.PlotFolderId, model.PlotFolderTitleAndTags, model.TodoField ?? "", model.Summary);
    }

    public Task PublishVersion(PublishPlotElementViewModel model) => plotService.PublishElementVersion(model.PlotVersionId, model.SendNotification, model.CommentText);
    public Task UnDeleteElement(PlotElementIdentification elementId) => plotService.UnPublishElement(elementId);

    public async Task UnPublishVersion(PlotVersionIdentification version)
    {
        await plotService.UnPublishElement(version.PlotElementId);
    }
}
