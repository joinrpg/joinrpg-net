using JoinRpg.Data.Interfaces;
using JoinRpg.Interfaces;
using JoinRpg.Portal.Infrastructure.DiscoverFilters;
using JoinRpg.Web.ProjectCommon.CurrentUser;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace JoinRpg.Portal.Infrastructure.IslandState;

/// <summary>
/// Заполняет <see cref="CurrentProjectAccessState"/> перед рендером страницы, которая относится к проекту:
/// состояние читается синхронно в конце рендера, а метаданные проекта грузятся асинхронно — поэтому здесь,
/// а не в фабрике сервиса.
/// </summary>
/// <remarks>
/// <para>Только для HTML-страниц (<see cref="ViewResult"/>, <see cref="PageResult"/>): webapi-ответам состояние
/// островов не нужно. На обычной странице проекта метаданные всё равно грузит меню, а кеш на запрос
/// (<see cref="JoinRpg.WebPortal.Managers.Projects.ProjectMetadataRepositoryCacheDecorator"/>) отдаёт их повторно без БД.</para>
/// <para>Страницу ошибки (перезапуск после исключения или по коду статуса) пропускаем: она не трогает БД
/// (#6232), а при сбое БД повторная загрузка уронила бы и её. По той же причине любой сбой загрузки — не
/// повод ронять страницу: прав нет, острова покажут интерфейс без мастерских действий, а сервер всё равно
/// проверит права на действии. Несуществующий проект — штатный исход (бот на /2024/home), не ошибка.</para>
/// </remarks>
public class CurrentProjectAccessResultFilter(
    CurrentProjectAccessState state,
    IProjectMetadataRepository projectMetadataRepository,
    ICurrentUserAccessor currentUserAccessor,
    ILogger<CurrentProjectAccessResultFilter> logger) : IAsyncResultFilter
{
    public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        var httpContext = context.HttpContext;
        if (context.Result is ViewResult or PageResult
            && !IsErrorPageReExecute(httpContext)
            && httpContext.Items.TryGetValue(Constants.ProjectIdName, out var rawProjectId)
            && rawProjectId is int projectId)
        {
            state.Access = await LoadAccess(new ProjectIdentification(projectId));
        }

        _ = await next();
    }

    private static bool IsErrorPageReExecute(HttpContext httpContext)
        => httpContext.Features.Get<IExceptionHandlerFeature>() is not null
        || httpContext.Features.Get<IStatusCodeReExecuteFeature>() is not null;

    private async Task<ProjectAccessDto?> LoadAccess(ProjectIdentification projectId)
    {
        ProjectInfo projectInfo;
        try
        {
            projectInfo = await projectMetadataRepository.GetProjectMetadata(projectId);
        }
        catch (JoinRpgEntityNotFoundException)
        {
            return null;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Не удалось загрузить права в проекте {projectId} для островов", projectId);
            return null;
        }

        var userId = currentUserAccessor.UserIdentificationOrDefault;
        var master = userId is null ? null : projectInfo.Masters.FirstOrDefault(m => m.UserId == userId);
        return new ProjectAccessDto(projectId, master?.Permissions ?? []);
    }
}
