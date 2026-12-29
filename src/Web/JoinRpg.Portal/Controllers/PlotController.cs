using JoinRpg.Data.Interfaces;
using JoinRpg.Data.Interfaces.Plots;
using JoinRpg.Domain;
using JoinRpg.Domain.Access;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.Interfaces;
using JoinRpg.Portal.Controllers.Common;
using JoinRpg.Portal.Infrastructure.Authorization;
using JoinRpg.Services.Interfaces;
using JoinRpg.Web.Models.Helpers;
using JoinRpg.Web.Models.Plot;
using JoinRpg.Web.Plots;
using JoinRpg.Web.Plots.Elements;
using JoinRpg.Web.Plots.Folders;
using Microsoft.AspNetCore.Mvc;

namespace JoinRpg.Portal.Controllers;

[Route("{projectId}/plots/[action]")]
public class PlotController(
    IPlotService plotService,
    IPlotRepository plotRepository,
    IUriService uriService,
    IProjectMetadataRepository projectMetadataRepository,
    ICurrentUserAccessor currentUserAccessor,
    JoinrpgMarkdownLinkRendererFactory linkRendererFactory,
    IPlotUriLocator plotUriLocator
    ) : JoinControllerGameBase
{
    [MasterAuthorize(Permission.CanManagePlots)]
    [HttpGet]
    public ActionResult Create(int projectId) => View(new PlotFolderFormViewModel { ProjectId = new(projectId) });

    // Каноничный адрес сюжета — короткий. Прежний …/edit?plotFolderId= работает для старых ссылок; Order = 1 нужен,
    // чтобы Url.Action и RedirectToAction строили короткий. Без :int короткий перехватил бы сам …/edit.
    [HttpGet("~/{projectId}/plots/{plotFolderId:int}")]
    [HttpGet(Order = 1)]
    [RequireMasterOrPublish]
    public async Task<ActionResult> Edit(PlotFolderIdentification? plotFolderId)
    {
        if (plotFolderId is null)
        {
            return NotFound();
        }
        var folder = await plotRepository.GetPlotFolderDetails(plotFolderId);
        if (folder == null)
        {
            return NotFound();
        }
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(plotFolderId.ProjectId);
        if (!AccessArgumentsFactory.CreatePlot(projectInfo, currentUserAccessor).CanViewFolder(folder.IsActive))
        {
            return NotFound();
        }
        var linkRenderer = await linkRendererFactory.Load(plotFolderId.ProjectId, [folder]);
        return View(new EditPlotFolderViewModel(folder, linkRenderer, currentUserAccessor, uriService, projectInfo));
    }

    #region Create elements
    [HttpGet, MasterAuthorize()]
    public async Task<ActionResult> CreateElement(ProjectIdentification projectId, PlotFolderIdentification? plotFolderId, PlotElementIdentification? copyFrom)
    {
        var folders = await plotRepository.GetPlotFolderHeaders(projectId);
        if (folders.Count == 0)
        {
            return RedirectToAction("Create", "Plot", new { projectId = projectId.Value });
        }

        PlotElementDetailsDto? originalElement = null;
        if (copyFrom is not null && copyFrom.ProjectId == projectId)
        {
            originalElement = await plotRepository.GetPlotElementDetails(copyFrom);
        }

        var projectInfo = await projectMetadataRepository.GetProjectMetadata(projectId);
        var selectedPlotFolderId = plotFolderId ?? copyFrom?.PlotFolderId;

        return View(new PlotElementCreateViewModel()
        {
            ProjectId = projectId,
            PlotFolderId = selectedPlotFolderId,
            ElementType = originalElement is null
                ? PlotElementTypeView.RegularPlot
                : (PlotElementTypeView)originalElement.ElementType,
            ProjectRolesListId = originalElement?.RolesListId,
            HasPlotEditAccess = projectInfo.HasMasterAccess(currentUserAccessor, Permission.CanManagePlots),
            Content = originalElement?.CurrentVersion.Content?.Value ?? PlotElementCreateViewModel.GetDefaultContent(),
            TodoField = originalElement?.LastVersionTodoField ?? "",
            TargetCharacters = [.. originalElement?.Target.CharacterTargets.Select(c => c.CharacterId) ?? []],
            TargetGroups = originalElement is null ? [] : GetActiveTargetGroups(originalElement, projectInfo),
        });
    }
    #endregion

    [HttpGet, MasterAuthorize(Permission.CanManagePlots)]
    public async Task<ActionResult> Delete(PlotFolderIdentification? plotFolderId)
    {
        if (plotFolderId is null)
        {
            return NotFound();
        }
        var folder = await plotRepository.GetPlotFolderDetails(plotFolderId);
        if (folder == null)
        {
            return NotFound();
        }
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(plotFolderId.ProjectId);
        var linkRenderer = await linkRendererFactory.Load(plotFolderId.ProjectId, [folder]);
        return View(new EditPlotFolderViewModel(folder, linkRenderer, currentUserAccessor, uriService, projectInfo));
    }

    [HttpPost, MasterAuthorize(Permission.CanManagePlots), ValidateAntiForgeryToken]
    public async Task<ActionResult> Delete(PlotFolderIdentification? plotFolderId, IFormCollection collection)
    {
        if (plotFolderId is null)
        {
            return NotFound();
        }
        try
        {
            await plotService.DeleteFolder(plotFolderId.ProjectId.Value, plotFolderId.PlotFolderId);
            return Redirect(plotUriLocator.GetListUri(plotFolderId.ProjectId).AbsoluteUri);
        }
        catch (Exception)
        {
            return await Delete(plotFolderId);
        }
    }

    [HttpGet, MasterAuthorize()]
    public async Task<ActionResult> EditElement(ProjectIdentification projectId, PlotElementIdentification elementId, int? version)
    {
        if (elementId.ProjectId != projectId)
        {
            return NotFound();
        }
        var element = await plotRepository.GetPlotElementDetails(elementId, version);
        if (element == null)
        {
            return NotFound();
        }
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(projectId);

        var viewModel = new PlotElementEditViewModel()
        {
            ProjectId = element.Id.ProjectId,
            ElementId = element.Id,
            PlotFolderName = element.PlotFolderMasterTitle,
            ElementType = (PlotElementTypeView)element.ElementType,
            ProjectRolesListId = element.RolesListId,
            ProjectRolesListName = element.RolesListId is null ? null : projectInfo.GetRolesListByIdOrDefault(element.RolesListId)?.Name,
            IsMasterOnly = element.IsMasterOnly,
            Status = element.GetStatus(),
            HasManageAccess = projectInfo.HasMasterAccess(currentUserAccessor, Permission.CanManagePlots),
            HasPublishedVersion = element.PublishedVersion != null,
            Target = element.Target,
            Content = element.CurrentVersion.Content?.Value ?? "",
            // TODO показывается от последней версии, даже когда открыта старая — так было и раньше.
            TodoField = element.LastVersionTodoField,
            TargetCharacters = [.. element.Target.CharacterTargets.Select(c => c.CharacterId)],
            TargetGroups = GetActiveTargetGroups(element, projectInfo),
        };
        return View(viewModel);
    }

    /// <summary>
    /// Удалённые группы остаются в привязке вводной, но выбор групп в форме их не показывает.
    /// Форма отправляет модель целиком, поэтому без фильтра она сохраняла бы привязку, которой мастер не видит.
    /// </summary>
    private static CharacterGroupIdentification[] GetActiveTargetGroups(PlotElementDetailsDto element, ProjectInfo projectInfo)
        => [.. element.Target.GroupTargets
            .Select(g => g.CharacterGroupId)
            .Where(id => projectInfo.GroupTree.GetGroupByIdOrDefault(id) is { IsActive: true })];

    [HttpGet, MasterAuthorize()]
    public async Task<ActionResult> ShowElementVersion(ProjectIdentification projectId, int plotFolderId, int plotElementId, int version, bool printMode)
    {
        var element = await plotRepository.GetPlotElementDetails(
            new PlotElementIdentification(projectId, plotFolderId, plotElementId), version);
        if (element == null)
        {
            return NotFound();
        }
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(projectId);
        return View(new PlotElementListItemViewModel(
            element,
            AccessArgumentsFactory.CreatePlot(projectInfo, currentUserAccessor),
            renderer: await linkRendererFactory.Load(element),
            printMode: printMode,
            projectInfo: projectInfo));
    }

}
