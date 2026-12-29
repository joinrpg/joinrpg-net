using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Web.Claims.UnifiedGrid;
using static JoinRpg.Portal.Test.UriRouting.LocatorTestIds;

namespace JoinRpg.Portal.Test.UriRouting;

public partial class UriLocatorRouteTests
{
    private static readonly LocatorCase[] ClaimsGridCases =
    [
        Case<IClaimsGridUriLocator>(l => l.GetGridUri(ProjectId, new UgFilterView(UgStatusFilterView.Active, UgProblemFilterView.None, null, null), null),
            ExpectedEndpoint.PageAt("/GamePages/Claims"),
            new { projectId = 1620, status = (string?)null, problems = (string?)null, characterGroupId = (string?)null, responsibleMasterId = (string?)null, export = (string?)null },
            variant: "без фильтров"),
        Case<IClaimsGridUriLocator>(
            l => l.GetGridUri(ProjectId, new UgFilterView(UgStatusFilterView.All, UgProblemFilterView.WithProblems, GroupId, new UserIdentification(512)), "xlsx"),
            ExpectedEndpoint.PageAt("/GamePages/Claims"),
            new { projectId = 1620, status = "All", problems = "WithProblems", characterGroupId = GroupId, responsibleMasterId = 512, export = "xlsx" },
            variant: "все фильтры"),
    ];
}
