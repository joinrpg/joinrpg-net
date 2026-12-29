using JoinRpg.Data.Interfaces;
using JoinRpg.Domain;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.Interfaces;
using JoinRpg.Services.Interfaces;
using JoinRpg.Web.Plots;
using JoinRpg.Web.Plots.Elements;
using JoinRpg.Web.Plots.Folders;

namespace JoinRpg.WebPortal.Managers.Plots;

internal class PlotViewService(
    IPlotRepository plotRepository,
    IPlotService plotService,
    IProjectMetadataRepository projectMetadataRepository,
    ICurrentUserAccessor currentUserAccessor) : IPlotClient
{
    public Task DeleteElement(PlotElementIdentification elementId) => plotService.DeleteElement(elementId);

    public async Task<PlotFolderDto[]> GetPlotFoldersList(ProjectIdentification projectId)
    {
        var allFolders = await plotRepository.GetPlotFolderHeaders(projectId);
        return [.. allFolders
            .Select(folder => new PlotFolderDto(folder.Id, folder.MasterTitle))
            .OrderBy(folder => folder.Name)
            ];
    }

    public async Task<PlotFolderFormViewModel> GetPlotFolderForEdit(PlotFolderIdentification plotFolderId)
    {
        _ = (await projectMetadataRepository.GetProjectMetadata(plotFolderId.ProjectId))
            .RequestMasterAccess(currentUserAccessor, Permission.CanManagePlots);

        var folder = await plotRepository.GetPlotFolderDetails(plotFolderId)
            ?? throw new JoinRpgEntityNotFoundException(plotFolderId.PlotFolderId, nameof(PlotFolderIdentification));
        return new PlotFolderFormViewModel
        {
            ProjectId = folder.Id.ProjectId,
            PlotFolderId = folder.Id,
            PlotFolderTitleAndTags = string.Join(" ", [folder.MasterTitle, .. folder.Tags.Select(tag => "#" + tag)]),
            Summary = folder.MasterSummary?.Value ?? "",
            TodoField = folder.TodoField,
            IsActive = folder.IsActive,
        };
    }

    // TODO из формы может прийти null (webapi, пустое поле) — это то же, что пустой TODO.
    public Task<PlotFolderIdentification> CreatePlotFolder(PlotFolderFormViewModel model)
        => plotService.CreatePlotFolder(model.ProjectId, model.PlotFolderTitleAndTags, model.TodoField ?? "", model.Summary);

    public Task UpdatePlotFolder(PlotFolderFormViewModel model)
    {
        ArgumentNullException.ThrowIfNull(model.PlotFolderId);
        // Форма присылает все поля сразу: пустое (в том числе null из webapi) стирает прежнее значение.
        return plotService.UpdatePlotFolder(model.PlotFolderId, new PlotFolderChanges
        {
            Title = model.PlotFolderTitleAndTags.RemoveTagNames(),
            Tags = [.. model.PlotFolderTitleAndTags.ExtractTagNames()],
            Summary = model.Summary ?? "",
            Todo = model.TodoField ?? "",
            // У удалённого сюжета кнопка этой же формы называется «Восстановить».
            RestoreDeleted = true,
        });
    }

    public async Task CreatePlotElement(PlotElementCreateViewModel model)
    {
        ArgumentNullException.ThrowIfNull(model.PlotFolderId);
        if (model.PublishNowForType)
        {
            // До создания: иначе отказ в публикации оставил бы созданную вводную, а повторная отправка — дубль.
            _ = (await projectMetadataRepository.GetProjectMetadata(model.PlotFolderId.ProjectId))
                .RequestMasterAccess(currentUserAccessor, Permission.CanManagePlots);
        }

        var versionId = await plotService.CreatePlotElement(
            model.PlotFolderId, model.Content, model.TodoField ?? "", model.TargetGroups ?? [], model.TargetCharacters ?? [],
            (PlotElementType)model.ElementType, model.IsMasterOnlyText, model.RolesListForType);

        if (model.PublishNowForType)
        {
            await plotService.PublishElementVersion(versionId, sendNotification: false, commentText: null);
        }
    }

    public async Task UpdatePlotElement(PlotElementEditViewModel model)
    {
        // Что показывала форма, то и сохраняем. Права по полям формы не определяем: полную правку
        // опубликованной вводной без права редактора сервис отвергнет сам.
        if (model.OnlyTextEditable)
        {
            await plotService.EditPlotElementText(model.ElementId, model.Content, model.TodoField ?? "");
        }
        else
        {
            await plotService.EditPlotElement(
                model.ElementId, model.Content, model.TodoField ?? "", model.TargetGroups ?? [], model.TargetCharacters ?? [],
                model.IsMasterOnlyText, model.RolesListForType);
        }
    }

    public Task PublishVersion(PublishPlotElementViewModel model) => plotService.PublishElementVersion(model.PlotVersionId, model.SendNotification, model.CommentText);
    public Task UnDeleteElement(PlotElementIdentification elementId) => plotService.UnPublishElement(elementId);

    public async Task UnPublishVersion(PlotVersionIdentification version)
    {
        await plotService.UnPublishElement(version.PlotElementId);
    }
}
