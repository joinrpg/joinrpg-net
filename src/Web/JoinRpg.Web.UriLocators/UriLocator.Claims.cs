using JoinRpg.Web.Claims.UnifiedGrid;

namespace JoinRpg.Web.UriLocators;

public sealed partial class UriLocator : IClaimsGridUriLocator
{
    Uri IClaimsGridUriLocator.GetGridUri(ProjectIdentification projectId, UgFilterView filter, string? export)
        => ClaimGrid(projectId, filter, export);

    private Uri ClaimGrid(ProjectIdentification projectId, UgFilterView filter, string? export = null)
        => Link($"/{projectId.Value}/claims{ClaimGridQuery.Build(filter, export: export)}");
}
