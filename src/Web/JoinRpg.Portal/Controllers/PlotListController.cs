using JoinRpg.Data.Interfaces;
using JoinRpg.Data.Interfaces.Plots;
using JoinRpg.Interfaces;
using JoinRpg.Portal.Controllers.Common;
using JoinRpg.Portal.Infrastructure.Authorization;
using JoinRpg.Web.Models.CharacterGroups;
using JoinRpg.Web.Models.Helpers;
using JoinRpg.Web.Models.Plot;
using JoinRpg.Web.Plots.Folders;
using Microsoft.AspNetCore.Mvc;

namespace JoinRpg.Portal.Controllers;

[Route("{projectId}/plots/[action]")]
public class PlotListController(
    IProjectRepository projectRepository,
    IPlotRepository plotRepository,
    IProjectMetadataRepository projectMetadataRepository,
    ICurrentUserAccessor currentUser,
    ICharacterGroupRepository charGroupRepository,
    JoinrpgMarkdownLinkRendererFactory linkRendererFactory
    ) : JoinControllerGameBase
{
    [RequireMasterOrPublish]
    [HttpGet]
    [HttpGet("~/{projectId}/plots")]
    public async Task<ActionResult> Index(ProjectIdentification projectId) => await PlotList(projectId, pf => true);

    [RequireMasterOrPublish]
    [HttpGet]
    public async Task<ActionResult> InWork(ProjectIdentification projectId) => await PlotList(projectId, pf => pf.InWork);

    [RequireMasterOrPublish]
    [HttpGet]
    public async Task<ActionResult> Ready(ProjectIdentification projectId) => await PlotList(projectId, pf => pf.Completed);

    [RequireMasterOrPublish]
    [HttpGet]
    public async Task<ActionResult> ByTag(int projectid, string tagname)
    {
        var allFolders = await plotRepository.GetPlotsByTag(new(projectid), tagname);
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(new(projectid));
        return View("Index", await BuildListAsync(allFolders, projectInfo, "Сюжеты по тегу «" + tagname + "»"));
    }


    [HttpGet("~/{ProjectId}/roles/{CharacterGroupId}/plots")]
    [RequireMasterOrPublish]
    public async Task<ActionResult> ForGroup(ProjectIdentification projectId, int characterGroupId)
    {

        var characterGroupId2 = new CharacterGroupIdentification(projectId, characterGroupId);
        var characterGroup = await projectRepository.GetGroupAsync(characterGroupId2);

        if (characterGroup == null)
        {
            return NotFound();
        }

        var projectInfo = await projectMetadataRepository.GetProjectMetadata(projectId);
        var characterGroupIds = projectInfo.GroupTree.GetChildGroupIdsIncludingThis(characterGroupId2).ToArray();

        //TODO slow 
        var characters = await projectRepository.GetCharacterByGroups(characterGroupIds);

        var targets = new TargetsInfo(
            [.. characters.Select(x => new CharacterTarget(x.GetId(), x.CharacterName))],
            [.. projectInfo.GroupTree.GetGroupsById(characterGroupIds).Select(x => new GroupTarget(x.Id, x.Name))]);
        var folders = await plotRepository.GetPlotsForTargets(projectId, targets);

        var charGroupFullInfo = await charGroupRepository.GetCharacterGroupFullInfo(characterGroupId2);
        if (charGroupFullInfo is null)
        {
            return NotFound();
        }

        var groupNavigation = new CharacterGroupDetailsViewModel(charGroupFullInfo, projectInfo, currentUser.UserIdentificationOrDefault, GroupNavigationPage.Plots);


        var list = await BuildListAsync(folders, projectInfo, "Сюжеты группы «" + characterGroup.CharacterGroupName + "»");

        return View("ForGroup", new PlotFolderListViewModelForGroup(list, groupNavigation));
    }

    [RequireMasterOrPublish]
    [HttpGet]
    public async Task<ActionResult> FlatList(ProjectIdentification projectId)
    {
        var folders = await plotRepository.GetActivePlotFolders(projectId);
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(projectId);
        var linkRenderer = await linkRendererFactory.Load(projectId, folders);
        return View(
            new PlotFolderFullListViewModel(
                folders,
                linkRenderer,
                currentUser,
                projectInfo));
    }

    [RequireMasterOrPublish]
    [HttpGet]
    public async Task<ActionResult> FlatListUnready(ProjectIdentification projectId)
    {
        var folders = await plotRepository.GetActivePlotFolders(projectId);
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(projectId);
        var linkRenderer = await linkRendererFactory.Load(projectId, folders);
        return View("FlatList",
            new PlotFolderFullListViewModel(folders, linkRenderer, currentUser, projectInfo, true));
    }

    private async Task<ActionResult> PlotList(ProjectIdentification projectId, Func<PlotFolderListItemDto, bool> predicate)
    {
        var allFolders = await plotRepository.GetPlots(projectId);
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(projectId);

        var folders = allFolders.Where(predicate).ToList(); // TODO перенести эту фильтрацию на фронт
        return View("Index", await BuildListAsync(folders, projectInfo, "Сюжеты"));
    }

    private async Task<PlotFolderListViewModel> BuildListAsync(IReadOnlyList<PlotFolderListItemDto> folders, ProjectInfo projectInfo, string title)
    {
        // Один рендерер на весь список: персонажи из директив всех сюжетов грузятся одним запросом.
        var linkRenderer = await linkRendererFactory.Load(projectInfo.ProjectId, folders);
        return PlotFolderListViewModelBuilder.ToPlotFolderListViewModel(folders, linkRenderer, currentUser, projectInfo, title);
    }
}
