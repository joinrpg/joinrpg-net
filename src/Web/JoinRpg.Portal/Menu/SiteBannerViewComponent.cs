using JoinRpg.Data.Interfaces;
using JoinRpg.Domain;
using JoinRpg.Interfaces;
using JoinRpg.Portal.Infrastructure.DiscoverFilters;
using Microsoft.AspNetCore.Mvc;

namespace JoinRpg.Portal.Menu;

/// <summary>
/// Баннер сайта (ADR034). Баннер для мастеров виден там же, где мастерское меню: на страницах проекта,
/// в котором пользователь — мастер.
/// </summary>
public class SiteBannerViewComponent(
    ICurrentUserAccessor currentUserAccessor,
    IProjectMetadataRepository projectMetadataRepository,
    ILogger<SiteBannerViewComponent> logger
    ) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync() => View("SiteBanner", await IsMasterPage());

    private async Task<bool> IsMasterPage()
    {
        // ViewBag.ProjectId — условие показа меню проекта в _Layout. В HttpContext.Items проект бывает и на страницах
        // без этого меню: туда попадает и ?projectId= из адреса
        if (currentUserAccessor.UserIdOrDefault is null
            || ViewData["ProjectId"] is null
            || HttpContext.TryGetProjectIdFromItems() is not ProjectIdentification projectId)
        {
            return false;
        }

        try
        {
            var projectInfo = await projectMetadataRepository.GetProjectMetadata(projectId);
            return projectInfo.HasMasterAccess(currentUserAccessor);
        }
        catch (JoinRpgEntityNotFoundException)
        {
            // Штатная ситуация: projectId из адреса, проекта может не быть, см. ProjectMenuViewComponent
            return false;
        }
        catch (Exception ex)
        {
            // Layout используется и страницей ошибки: она не должна падать из-за баннера
            logger.LogError(ex, "Не удалось определить, мастерская ли страница, баннер для мастеров не показываем");
            return false;
        }
    }
}
