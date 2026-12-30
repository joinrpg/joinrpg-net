using JoinRpg.Data.Interfaces;
using JoinRpg.Interfaces;
using JoinRpg.Portal.Infrastructure.DiscoverFilters;
using JoinRpg.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace JoinRpg.Portal.Infrastructure;

/// <summary>
/// Ловит <see cref="NoAccessToProjectException"/> и <see cref="ProjectDeactivatedException"/> и показывает
/// страницу ошибки вместо 500. На контроллеры ставится атрибутом <c>[TypeFilter]</c> на <c>JoinControllerGameBase</c>,
/// на Razor Pages — через <c>ConfigureFilter</c> в <c>Startup</c>: без этой регистрации страницы отдают 500 (#5983).
/// </summary>
public class CaptureNoAccessExceptionFilter : IAsyncExceptionFilter
{
    public async Task OnExceptionAsync(ExceptionContext filterContext)
    {
        if (filterContext.Exception is NoAccessToProjectException noAccessException)
        {
            filterContext.Result = await CreateNoAccessToProjectView(noAccessException, filterContext.HttpContext);
        }


        if (filterContext.Exception is ProjectDeactivatedException projectDeactivatedException)
        {
            filterContext.Result = CreateNotActiveProjectView(projectDeactivatedException);
        }
    }

    private static async Task<ViewResult> CreateNoAccessToProjectView(NoAccessToProjectException exception, HttpContext httpContext)
    {
        var viewResult = new ViewResult()
        {
            ViewName = "ErrorNoAccessToProject",
            ViewData = new ViewDataDictionary(new EmptyModelMetadataProvider(), new ModelStateDictionary()),
        };
        viewResult.ViewData[Constants.ProjectIdName] = exception.ProjectId.Value;
        var projectMetadataRepository = httpContext.RequestServices.GetRequiredService<IProjectMetadataRepository>();
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(exception.ProjectId);
        var currentUserAccessor = httpContext.RequestServices.GetRequiredService<ICurrentUserAccessor>();
        viewResult.ViewData.Model = NoAccessToProjectViewModelBuilder.Build(
            projectInfo,
            currentUserAccessor.UserIdentificationOrDefault,
            exception.Permission);
        return viewResult;
    }

    private static ViewResult CreateNotActiveProjectView(ProjectDeactivatedException exception)
    {
        var viewResult = new ViewResult()
        {
            ViewName = "ErrorNotActiveProject",
            ViewData = new ViewDataDictionary(new EmptyModelMetadataProvider(), new ModelStateDictionary()),
        };
        viewResult.ViewData[Constants.ProjectIdName] = exception.ProjectId.Value;
        viewResult.ViewData["ProjectBlocked"] = exception is ProjectBlockedException;
        return viewResult;
    }
}
