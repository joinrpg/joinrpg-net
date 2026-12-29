using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.Portal.Controllers;
using JoinRpg.Web.Plots;
using JoinRpg.Web.Plots.Folders;
using static JoinRpg.Portal.Test.UriRouting.LocatorTestIds;

namespace JoinRpg.Portal.Test.UriRouting;

public partial class UriLocatorRouteTests
{
    private static readonly PlotFolderIdentification PlotFolderId = new(ProjectId, 17);
    private static readonly PlotElementIdentification PlotElementId = new(PlotFolderId, 230);
    private static readonly PlotVersionIdentification PlotVersionId = new(PlotElementId, 4);

    private static readonly LocatorCase[] PlotCases =
    [
        Case<IUriLocator<PlotFolderIdentification>>(l => l.GetUri(PlotFolderId),
            ExpectedEndpoint.ActionOf<PlotController>(nameof(PlotController.Edit)),
            new { projectId = 1620, plotFolderId = 17 }),
        Case<IUriLocator<PlotElementIdentification>>(l => l.GetUri(PlotElementId),
            ExpectedEndpoint.ActionOf<PlotController>(nameof(PlotController.EditElement)),
            new { projectId = 1620, elementId = PlotElementId.ToString() }),
        Case<IUriLocator<PlotVersionIdentification>>(l => l.GetUri(PlotVersionId),
            ExpectedEndpoint.ActionOf<PlotController>(nameof(PlotController.ShowElementVersion)),
            new { projectId = 1620, plotFolderId = 17, plotElementId = 230, version = 4, printMode = (bool?)null }),

        Case<IPlotUriLocator>(l => l.GetListUri(ProjectId),
            ExpectedEndpoint.ActionOf<PlotListController>(nameof(PlotListController.Index)),
            new { projectId = 1620 }),
        Case<IPlotUriLocator>(l => l.GetListUri(ProjectId, PlotListFilterView.InWork),
            ExpectedEndpoint.ActionOf<PlotListController>(nameof(PlotListController.Index)),
            new { projectId = 1620, status = "InWork" },
            variant: "с фильтром"),
        Case<IPlotUriLocator>(l => l.GetElementInFolderUri(PlotElementId),
            ExpectedEndpoint.ActionOf<PlotController>(nameof(PlotController.Edit)),
            new { projectId = 1620, plotFolderId = 17 },
            fragment: "#panelPlotElement230"),
        // Составной id строкой — проверяем, что он доходит до action без искажений.
        Case<IPlotUriLocator>(l => l.GetEditElementUri(PlotElementId),
            ExpectedEndpoint.ActionOf<PlotController>(nameof(PlotController.EditElement)),
            new { projectId = 1620, elementId = PlotElementId.ToString() }),
        Case<IPlotUriLocator>(l => l.GetCopyElementUri(PlotElementId),
            ExpectedEndpoint.ActionOf<PlotController>(nameof(PlotController.CreateElement)),
            new { projectId = 1620, plotFolderId = 17, copyFrom = PlotElementId.ToString() }),
        Case<IPlotUriLocator>(l => l.GetVersionUri(PlotVersionId),
            ExpectedEndpoint.ActionOf<PlotController>(nameof(PlotController.ShowElementVersion)),
            new { projectId = 1620, plotFolderId = 17, plotElementId = 230, version = 4, printMode = (bool?)null }),
        Case<IPlotUriLocator>(l => l.GetPrintVersionUri(PlotVersionId),
            ExpectedEndpoint.ActionOf<PlotController>(nameof(PlotController.ShowElementVersion)),
            new { projectId = 1620, plotFolderId = 17, plotElementId = 230, version = 4, printMode = true }),
    ];
}
