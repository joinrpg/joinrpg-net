using JoinRpg.Web.Plots.Folders;

namespace JoinRpg.Web.Plots;

public interface IPlotUriLocator
{
    /// <summary>Список сюжетов проекта, при необходимости — с выбранным фильтром.</summary>
    Uri GetListUri(ProjectIdentification projectId, PlotListFilterView filter = PlotListFilterView.All);

    /// <summary>Вводная в списке своего сюжета — с якорем, раскрывающим её панель.</summary>
    Uri GetElementInFolderUri(PlotElementIdentification elementId);

    Uri GetEditElementUri(PlotElementIdentification elementId);

    /// <summary>Создание новой вводной копированием этой.</summary>
    Uri GetCopyElementUri(PlotElementIdentification elementId);

    Uri GetVersionUri(PlotVersionIdentification versionId);

    Uri GetPrintVersionUri(PlotVersionIdentification versionId);
}

public static class PlotElementAnchor
{
    /// <summary>Id панели вводной в списке сюжета — на него ведёт <see cref="IPlotUriLocator.GetElementInFolderUri"/>.</summary>
    public static string For(PlotElementIdentification elementId) => $"panelPlotElement{elementId.PlotElementId}";
}
