using JoinRpg.Data.Interfaces;
using Serilog.Context;

namespace JoinRpg.Portal.Infrastructure.DiscoverFilters;

/// <summary>
/// Store projectId for CurrentProjectAccessor
/// </summary>
/// <remarks>
/// Это чисто синтаксический разбор запроса: id проекта берётся из значения <c>{projectId}</c>
/// выбранного маршрута, а если в маршруте его нет — из query (так его передают многие webapi-эндпоинты).
/// Роутинг к этому моменту уже отработал: <c>UseRouting</c> неявно стоит в начале пайплайна.
/// В базу middleware не ходит и существование проекта не проверяет. Контракт HttpContext.Items здесь —
/// «какой проект запрошен», а не «какой проект существует»: на этом значении строятся
/// Serilog-обогащение логов, привязка моделей и проверки доступа, и им важно видеть исходный
/// запрошенный id даже тогда, когда проекта нет.
/// Проверять существование прямо тут означало бы тянуть тяжёлую загрузку метаданных проекта
/// (ProjectLoaderCommon.GetProjectWithFieldsAsync) на каждый проектный запрос —
/// до аутентификации, в том числе для ботового мусора, который в кеш не попадает.
/// Поэтому «проекта нет» обрабатывают потребители: <see cref="IProjectMetadataRepository"/>
/// бросает <see cref="ProjectNotFoundException"/>, и это штатный исход, а не ошибка. Не пойманное
/// потребителем, оно превращается в 404 без ошибки в логе (<see cref="PortalExceptionHandling"/>).
/// Синтаксически битый <c>{projectId}</c> в маршруте (мусор от сканеров) middleware отсекает
/// сразу ответом 404 — до авторизации и биндинга, иначе в экшн пришёл бы <c>null</c> вместо
/// <see cref="ProjectIdentification"/> и запрос упал бы с 500 (#6480).
/// </remarks>
public class DiscoverProjectMiddleware(RequestDelegate nextDelegate)
{

    /// <inheritedoc />
    public async Task InvokeAsync(HttpContext context)
    {
        HttpRequest request = context.Request;

        ProjectIdentification? projectId;
        if (request.TryGetRouteProjectId(out var routeProjectId))
        {
            if (routeProjectId is null)
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }
            projectId = routeProjectId;
        }
        else
        {
            projectId = request.Query.TryExtractFromQuery();
        }

        if (projectId is not null)
        {
            context.Items[Constants.ProjectIdName] = projectId.Value;
            _ = LogContext.PushProperty(Constants.ProjectIdName, projectId);
        }

        await nextDelegate(context);
    }


}
