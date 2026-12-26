using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.Web.Plots;

namespace JoinRpg.Web.UriLocators;

public sealed partial class UriLocator :
    IUriLocator<PlotFolderIdentification>,
    IUriLocator<PlotElementIdentification>,
    IUriLocator<PlotVersionIdentification>,
    IPlotUriLocator
{
    Uri IUriLocator<PlotFolderIdentification>.GetUri(PlotFolderIdentification target)
        => Link($"/{target.ProjectId.Value}/plots/edit?plotFolderId={target.PlotFolderId}");

    Uri IUriLocator<PlotElementIdentification>.GetUri(PlotElementIdentification target) => EditElementUri(target);

    Uri IUriLocator<PlotVersionIdentification>.GetUri(PlotVersionIdentification target) => VersionUri(target, "");

    Uri IPlotUriLocator.GetListUri(ProjectIdentification projectId) => Link($"/{projectId.Value}/plots");

    Uri IPlotUriLocator.GetElementInFolderUri(PlotElementIdentification elementId)
        => Link($"/{elementId.ProjectId.Value}/plots/edit?plotFolderId={elementId.PlotFolderId.PlotFolderId}#{PlotElementAnchor.For(elementId)}");

    Uri IPlotUriLocator.GetEditElementUri(PlotElementIdentification elementId) => EditElementUri(elementId);

    private Uri EditElementUri(PlotElementIdentification elementId)
        => Link($"/{elementId.ProjectId.Value}/plots/editelement?elementId={Escape(elementId)}");

    Uri IPlotUriLocator.GetCopyElementUri(PlotElementIdentification elementId)
        => Link($"/{elementId.ProjectId.Value}/plots/createelement?plotFolderId={elementId.PlotFolderId.PlotFolderId}&copyFrom={Escape(elementId)}");

    Uri IPlotUriLocator.GetVersionUri(PlotVersionIdentification versionId) => VersionUri(versionId, "");

    Uri IPlotUriLocator.GetPrintVersionUri(PlotVersionIdentification versionId) => VersionUri(versionId, "&printMode=true");

    private Uri VersionUri(PlotVersionIdentification versionId, string suffix)
        => Link($"/{versionId.ProjectId.Value}/plots/showelementversion?plotFolderId={versionId.PlotFolderId.PlotFolderId}&plotElementId={versionId.PlotElementId.PlotElementId}&version={versionId.Version}{suffix}");
}
