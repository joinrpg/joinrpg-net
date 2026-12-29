namespace JoinRpg.Web.Claims.UnifiedGrid;

/// <summary>Ссылки на мастерский грид заявок <c>/{projectId}/claims</c> (ADR027).</summary>
public interface IClaimsGridUriLocator
{
    /// <param name="export">Формат выгрузки (<c>xlsx</c>, <c>csv</c>); <c>null</c> — сама страница.</param>
    Uri GetGridUri(ProjectIdentification projectId, UgFilterView filter, string? export = null);
}
