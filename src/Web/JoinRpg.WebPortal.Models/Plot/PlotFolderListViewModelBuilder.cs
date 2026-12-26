using JoinRpg.Data.Interfaces.Plots;
using JoinRpg.Domain.Access;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.Interfaces;
using JoinRpg.Web.Plots.Folders;

namespace JoinRpg.Web.Models.Plot;

public static class PlotFolderListViewModelBuilder
{
    /// <remarks>
    /// Модель — параметр WebAssembly-острова, то есть целиком попадает в исходник страницы. Поэтому
    /// не-мастеру в неё не кладутся TODO и удалённые сюжеты. Статус остаётся: он и так
    /// виден не-мастеру по страницам «в работе» и «готовые».
    /// </remarks>
    public static PlotFolderListViewModel ToPlotFolderListViewModel(IEnumerable<PlotFolderListItemDto> folders, ICurrentUserAccessor currentUser, ProjectInfo projectInfo, string title)
    {
        var plotAccessArguments = AccessArgumentsFactory.CreatePlot(projectInfo, currentUser);

        var items = folders
            .Where(f => plotAccessArguments.CanViewFolder(f.IsActive))
            .Select(f => CreateItem(f, plotAccessArguments))
            .ToList();

        return new PlotFolderListViewModel(projectInfo.ProjectId, items, plotAccessArguments, title);
    }

    private static PlotFolderListItemViewModel CreateItem(PlotFolderListItemDto folder, PlotAccessArguments plotAccessArguments)
    {
        return new PlotFolderListItemViewModel(
            folder.Id,
            folder.MasterTitle,
            // Не-мастер попадает сюда, только когда сюжет игры опубликован для всех.
            plotAccessArguments.HasMasterAccess ? folder.ActiveElementsCount : folder.ElementsVisibleToAllCount,
            plotAccessArguments.HasMasterAccess ? folder.TodoField : "",
            folder.Tags,
            folder.GetStatus(),
            plotAccessArguments);
    }
}
