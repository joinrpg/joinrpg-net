namespace JoinRpg.Web.Claims.UnifiedGrid;

/// <summary>
/// Query string грида заявок (ADR027 §5) — одна запись фильтра и для острова, и для ссылок с
/// редиректами. Браузер кеширует 301, поэтому имена и формат значений менять нельзя.
/// </summary>
public static class ClaimGridQuery
{
    /// <summary>
    /// Строка вместе с <c>?</c>; пустая, если всё по умолчанию. Значения по умолчанию не пишутся:
    /// «Активные, первая страница, без фильтров» и есть адрес без query.
    /// </summary>
    /// <param name="export">Формат выгрузки (<c>xlsx</c>, <c>csv</c>); пусто — обычная страница.</param>
    public static string Build(UgFilterView filter, int? page = null, string? export = null, bool withoutPersonalData = false)
    {
        var query = new List<string>();
        if (filter.Status != UgStatusFilterView.Active)
        {
            query.Add($"{UgQueryParameterNames.Status}={filter.Status}");
        }
        if (page > 1)
        {
            query.Add($"{UgQueryParameterNames.Page}={page}");
        }
        if (filter.Problems != UgProblemFilterView.None)
        {
            query.Add($"{UgQueryParameterNames.Problems}={filter.Problems}");
        }
        if (filter.Group is { } group)
        {
            query.Add($"{UgQueryParameterNames.CharacterGroupId}={Uri.EscapeDataString(group.ToString())}");
        }
        if (filter.Responsible is { } responsible)
        {
            query.Add($"{UgQueryParameterNames.ResponsibleMasterId}={responsible.Value}");
        }
        if (!string.IsNullOrEmpty(export))
        {
            query.Add($"{UgQueryParameterNames.Export}={Uri.EscapeDataString(export)}");
        }
        if (withoutPersonalData)
        {
            query.Add($"{UgQueryParameterNames.WithoutPersonalData}=true");
        }
        return query.Count == 0 ? "" : $"?{string.Join("&", query)}";
    }
}
