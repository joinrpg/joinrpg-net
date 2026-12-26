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
    ILogger<PlotController> logger,
    JoinrpgMarkdownLinkRendererFactory linkRendererFactory
    ) : JoinControllerGameBase
{
    [MasterAuthorize(Permission.CanManagePlots)]
    [HttpGet]
    public ActionResult Create(int projectId) => View(new PlotFolderFormViewModel { ProjectId = new(projectId) });

    [HttpGet, RequireMasterOrPublish]
    public async Task<ActionResult> Edit(int projectId, int plotFolderId)
    {
        var folder = await plotRepository.GetPlotFolderDetails(new PlotFolderIdentification(projectId, plotFolderId));
        if (folder == null)
        {
            return NotFound();
        }
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(new(projectId));
        if (!AccessArgumentsFactory.CreatePlot(projectInfo, currentUserAccessor).CanViewFolder(folder.IsActive))
        {
            return NotFound();
        }
        var linkRenderer = await linkRendererFactory.Load(new(projectId), [folder]);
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
            TargetGroups = [.. originalElement?.Target.GroupTargets.Select(g => g.CharacterGroupId) ?? []],
        });
    }

    [HttpPost, MasterAuthorize(), ValidateAntiForgeryToken]
    public async Task<ActionResult> CreateElement(ProjectIdentification projectId, PlotFolderIdentification? plotFolderId, string content,
      string todoField, IReadOnlyCollection<CharacterIdentification> targetCharacters, IReadOnlyCollection<CharacterGroupIdentification> targetGroups, PlotElementTypeView elementType, bool publishNow, bool isMasterOnly,
      ProjectRolesListIdentification? projectRolesListId)
    {
        // Сюжет могли не выбрать: биндер на пустое значение молча даёт null, ошибки в ModelState нет.
        if (plotFolderId is null)
        {
            ModelState.AddModelError("", "Выберите сюжет");
            ShowBindingErrorsInSummary();
            return await ShowFormAgain();
        }

        // Биндер мог отвергнуть идентификатор цели (чужой проект, нераспознанная строка) — тогда
        // элемент просто не попал в коллекцию. Создавать вводную с молча урезанным списком целей
        // нельзя: показываем форму с ошибкой привязки.
        if (!ModelState.IsValid)
        {
            ShowBindingErrorsInSummary();
            return await ShowFormAgain();
        }

        try
        {
            var versionId =
                await plotService.CreatePlotElement(plotFolderId, content, todoField, targetGroups, targetCharacters, (PlotElementType)elementType, isMasterOnly, projectRolesListId);

            if (publishNow && string.IsNullOrWhiteSpace(todoField) && (isMasterOnly || targetGroups.Count != 0 || targetCharacters.Count != 0))
            {
                await plotService.PublishElementVersion(versionId, sendNotification: false, commentText: null);
            }
            return ReturnToPlot(plotFolderId);
        }
        catch (Exception exception)
        {
            AddModelException(exception);
            return await ShowFormAgain();
        }

        async Task<ActionResult> ShowFormAgain()
        {
            // Папка запрашивается только чтобы отличить «нет такой папки» от ошибки создания:
            // так было и раньше, до перехода на DTO.
            if (plotFolderId is not null && await plotRepository.GetPlotFolderDetails(plotFolderId) == null)
            {
                return NotFound();
            }
            var projectInfo = await projectMetadataRepository.GetProjectMetadata(projectId);
            return View(new PlotElementCreateViewModel()
            {
                ProjectId = projectId,
                PlotFolderId = plotFolderId,
                ElementType = elementType,
                IsMasterOnly = isMasterOnly,
                ProjectRolesListId = projectRolesListId,
                Content = content ?? "",
                TodoField = todoField ?? "",
                TargetCharacters = [.. targetCharacters],
                TargetGroups = [.. targetGroups],
                HasPlotEditAccess = projectInfo.HasMasterAccess(currentUserAccessor, Permission.CanManagePlots),
                PublishNow = publishNow,
            });
        }
    }
    #endregion

    [HttpGet, MasterAuthorize(Permission.CanManagePlots)]
    public async Task<ActionResult> Delete(int projectId, int plotFolderId)
    {
        var folder = await plotRepository.GetPlotFolderDetails(new(projectId, plotFolderId));
        if (folder == null)
        {
            return NotFound();
        }
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(new(projectId));
        var linkRenderer = await linkRendererFactory.Load(new(projectId), [folder]);
        return View(new EditPlotFolderViewModel(folder, linkRenderer, currentUserAccessor, uriService, projectInfo));
    }

    [HttpPost, MasterAuthorize(Permission.CanManagePlots), ValidateAntiForgeryToken]
    public async Task<ActionResult> Delete(int projectId, int plotFolderId, IFormCollection collection)
    {
        try
        {
            await plotService.DeleteFolder(projectId, plotFolderId);
            return RedirectToAction("Index", "PlotList", new { projectId });
        }
        catch (Exception)
        {
            return await Delete(projectId, plotFolderId);
        }
    }
    private RedirectToActionResult ReturnToPlot(PlotFolderIdentification plotFolderId) => RedirectToAction("Edit", new { projectId = plotFolderId.ProjectId.Value, plotFolderId = plotFolderId.PlotFolderId });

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
        return View(await CreateEditElementViewModel(element));
    }

    [HttpPost, MasterAuthorize()]
    public async Task<ActionResult> EditElement(int plotelementid, int plotFolderId, ProjectIdentification projectId, string content, string todoField,
      IReadOnlyCollection<CharacterIdentification> targetCharacters, IReadOnlyCollection<CharacterGroupIdentification> targetGroups, bool isMasterOnly,
      ProjectRolesListIdentification? projectRolesListId)
    {
        var id = new PlotElementIdentification(projectId, plotFolderId, plotelementid);

        // Биндер мог отвергнуть идентификатор цели (чужой проект, нераспознанная строка) — тогда
        // элемент просто не попал в коллекцию. Сохранять вводную с молча урезанным списком целей
        // нельзя: показываем форму с ошибкой привязки.
        if (!ModelState.IsValid)
        {
            ShowBindingErrorsInSummary();
            return await ShowFormAgain();
        }

        try
        {
            var project = await projectMetadataRepository.GetProjectMetadata(projectId);
            if (project.HasMasterAccess(currentUserAccessor, Permission.CanManagePlots))
            {
                await plotService.EditPlotElement(id, content, todoField, targetGroups, targetCharacters, isMasterOnly, projectRolesListId);
            }
            else
            {
                await plotService.EditPlotElementText(id, content, todoField);
            }
            return ReturnToPlot(id.PlotFolderId);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Ошибка при изменении вводной {plotElementId}", plotelementid);
            AddModelException(ex);
            return await ShowFormAgain();
        }

        async Task<ActionResult> ShowFormAgain()
        {
            var element = await plotRepository.GetPlotElementDetails(id);
            if (element == null)
            {
                return NotFound();
            }
            var viewModel = await CreateEditElementViewModel(element);
            // Возвращаем то, что ввёл мастер, а не то, что лежит в базе. Пустые поля формы приходят как null.
            viewModel.Content = content ?? "";
            viewModel.TodoField = todoField ?? "";
            viewModel.IsMasterOnly = isMasterOnly;
            viewModel.ProjectRolesListId = projectRolesListId;
            viewModel.TargetCharacters = [.. targetCharacters];
            viewModel.TargetGroups = [.. targetGroups];
            return View(viewModel);
        }
    }

    private async Task<PlotElementEditViewModel> CreateEditElementViewModel(PlotElementDetailsDto element)
    {
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(element.Id.ProjectId);

        return new PlotElementEditViewModel()
        {
            ProjectId = element.Id.ProjectId.Value,
            PlotFolderId = element.Id.PlotFolderId,
            PlotElementId = element.Id.PlotElementId,
            PlotFolderName = element.PlotFolderMasterTitle,
            ElementType = (PlotElementTypeView)element.ElementType,
            ProjectRolesListId = element.RolesListId,
            IsMasterOnly = element.IsMasterOnly,
            Status = element.GetStatus(),
            HasManageAccess = projectInfo.HasMasterAccess(currentUserAccessor, Permission.CanManagePlots),
            HasPublishedVersion = element.PublishedVersion != null,
            Target = element.Target,
            Content = element.CurrentVersion.Content?.Value ?? "",
            // TODO показывается от последней версии, даже когда открыта старая — так было и раньше.
            TodoField = element.LastVersionTodoField,
            TargetCharacters = [.. element.Target.CharacterTargets.Select(c => c.CharacterId)],
            TargetGroups = [.. element.Target.GroupTargets.Select(g => g.CharacterGroupId)],
        };
    }

    /// <summary>
    /// Биндер вешает ошибки на имена полей, а формы вводной показывают только общие ошибки:
    /// без переноса мастер не узнал бы, почему ничего не сохранилось.
    /// </summary>
    private void ShowBindingErrorsInSummary()
    {
        var messages = ModelState
            .Where(entry => entry.Key != "")
            .SelectMany(entry => entry.Value?.Errors ?? [])
            .Select(error => error.ErrorMessage)
            .Distinct()
            .ToList();
        foreach (var message in messages)
        {
            ModelState.AddModelError("", message);
        }
    }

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
