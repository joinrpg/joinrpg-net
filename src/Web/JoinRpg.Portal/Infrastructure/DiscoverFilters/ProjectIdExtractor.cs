namespace JoinRpg.Portal.Infrastructure.DiscoverFilters;

internal static class ProjectIdExtractor
{

    public static ProjectIdentification? TryGetProjectIdFromItems(this HttpContext httpContext)
    {
        if (httpContext.Items.TryGetValue(Constants.ProjectIdName, out var projectIdBoxed))
        {
            if (projectIdBoxed is int projectId)
            {
                return new(projectId);
            }
        }
        return null;
    }

    /// <summary>
    /// Есть ли в выбранном маршруте непустой <c>{projectId}</c>. Если есть, <paramref name="projectId"/> —
    /// результат его разбора: <c>null</c> значит, что значение не разбирается в <see cref="ProjectIdentification"/>
    /// (например, мусор от сканеров SQL-инъекций), и такой запрос не может относиться ни к одному проекту.
    /// </summary>
    public static bool TryGetRouteProjectId(this HttpRequest request, out ProjectIdentification? projectId)
    {
        if (!request.RouteValues.TryGetValue(Constants.ProjectIdName, out var raw) || raw is not string { Length: > 0 } text)
        {
            projectId = null;
            return false;
        }
        projectId = ProjectIdentification.TryParse(text, null, out var parsed) ? parsed : null;
        return true;
    }

    public static ProjectIdentification? TryExtractFromQuery(this IQueryCollection query)
    {
        if (query.ContainsKey(Constants.ProjectIdName))
        {
            if (int.TryParse(query[Constants.ProjectIdName], out var projectId))
            {
                return new(projectId);
            }
            else if (ProjectIdentification.TryParse(query[Constants.ProjectIdName], null, out var projectId2))
            {
                return projectId2;
            }
            else
            {
                return null;
            }
        }
        else
        {
            return null;
        }
    }
}
