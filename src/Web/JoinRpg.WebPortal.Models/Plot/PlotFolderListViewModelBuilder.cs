using JoinRpg.Data.Interfaces.Plots;
using JoinRpg.Domain.Access;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.Interfaces;
using JoinRpg.Markdown;
using JoinRpg.Web.Plots.Folders;

namespace JoinRpg.Web.Models.Plot;

public static class PlotFolderListViewModelBuilder
{
    /// <remarks>
    /// Модель — параметр WebAssembly-острова, то есть целиком попадает в исходник страницы. Поэтому
    /// не-мастеру в неё не кладутся TODO и удалённые сюжеты. Статус остаётся, хотя
    /// на странице не-мастеру не показывается: готовность сюжета — не секрет.
    /// </remarks>
    public static PlotFolderListViewModel ToPlotFolderListViewModel(IEnumerable<PlotFolderListItemDto> folders, ILinkRenderer linkRenderer, ICurrentUserAccessor currentUser, ProjectInfo projectInfo, string title)
    {
        var plotAccessArguments = AccessArgumentsFactory.CreatePlot(projectInfo, currentUser);

        var items = folders
            .Where(f => plotAccessArguments.CanViewFolder(f.IsActive))
            .Select(f => CreateItem(f, plotAccessArguments, linkRenderer))
            .ToList();

        return new PlotFolderListViewModel(projectInfo.ProjectId, items, plotAccessArguments, title);
    }

    private static PlotFolderListItemViewModel CreateItem(PlotFolderListItemDto folder, PlotAccessArguments plotAccessArguments, ILinkRenderer linkRenderer)
    {
        return new PlotFolderListItemViewModel(
            folder.Id,
            folder.MasterTitle,
            // Не-мастер попадает сюда, только когда сюжет игры опубликован для всех.
            plotAccessArguments.HasMasterAccess ? folder.ActiveElementsCount : folder.ElementsVisibleToAllCount,
            plotAccessArguments.HasMasterAccess ? folder.TodoField : "",
            PlotFolderSummaryBuilder.Build(folder, plotAccessArguments, linkRenderer),
            folder.Tags,
            folder.GetStatus(),
            plotAccessArguments);
    }
}
