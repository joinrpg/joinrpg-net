using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.Portal.Controllers.WebApi;
using JoinRpg.Web.Plots;
using JoinRpg.Web.Plots.Elements;
using JoinRpg.Web.Plots.Folders;
using Microsoft.AspNetCore.Mvc;

namespace JoinRpg.Portal.Test.Controllers;

/// <summary>
/// Форма вводной: проект из адреса (по нему проверены права) должен совпадать с проектом формы, сюжета и вводной,
/// а отказ сервиса доходит до мастера текстом.
/// </summary>
public class PlotControllerElementFormTest
{
    private static readonly ProjectIdentification ProjectId = new(1611);
    private static readonly ProjectIdentification OtherProjectId = new(1612);

    private readonly FakeClient client = new();

    private PlotController CreateController() => new(client);

    private static PlotElementCreateViewModel CreateForm(ProjectIdentification projectId, ProjectIdentification folderProjectId)
        => new() { ProjectId = projectId, PlotFolderId = new(folderProjectId, 7), HasPlotEditAccess = true, Content = "Текст" };

    private static PlotElementEditViewModel EditForm(ProjectIdentification projectId, ProjectIdentification elementProjectId)
        => new() { ProjectId = projectId, ElementId = new(elementProjectId, 7, 8), Content = "Текст" };

    [Fact]
    public async Task OtherProject_Refused()
    {
        foreach (var result in new[]
        {
            await CreateController().CreatePlotElement(ProjectId, CreateForm(OtherProjectId, OtherProjectId)),
            await CreateController().CreatePlotElement(ProjectId, CreateForm(ProjectId, OtherProjectId)),
            await CreateController().UpdatePlotElement(ProjectId, EditForm(OtherProjectId, OtherProjectId)),
            await CreateController().UpdatePlotElement(ProjectId, EditForm(ProjectId, OtherProjectId)),
        })
        {
            _ = result.ShouldBeOfType<UnauthorizedResult>();
        }
        client.Calls.ShouldBe(0);
    }

    [Fact]
    public async Task InvalidForm_BadRequestWithReason()
    {
        var controller = CreateController();
        controller.ModelState.AddModelError(nameof(PlotElementCreateViewModel.PlotFolderId), "Выберите сюжет");

        var result = await controller.CreatePlotElement(ProjectId, CreateForm(ProjectId, ProjectId));

        result.ShouldBeOfType<BadRequestObjectResult>().Value.ShouldBe("Выберите сюжет");
        client.Calls.ShouldBe(0);
    }

    [Fact]
    public async Task ServiceRefusal_BadRequestWithReason()
    {
        client.FailWith = new JoinValidationException("Для вводной-сетки выберите сетку ролей.");
        (await CreateController().UpdatePlotElement(ProjectId, EditForm(ProjectId, ProjectId)))
            .ShouldBeOfType<BadRequestObjectResult>().Value.ShouldBe("Для вводной-сетки выберите сетку ролей.");

        client.FailWith = new FieldRequiredException("Текст");
        (await CreateController().CreatePlotElement(ProjectId, CreateForm(ProjectId, ProjectId)))
            .ShouldBeOfType<BadRequestObjectResult>().Value.ShouldBe("Текст — обязательное поле");
    }

    private sealed class FakeClient : IPlotClient
    {
        public int Calls { get; private set; }

        public Exception? FailWith { get; set; }

        public Task CreatePlotElement(PlotElementCreateViewModel model) => Complete();
        public Task UpdatePlotElement(PlotElementEditViewModel model) => Complete();

        private Task Complete()
        {
            Calls++;
            return FailWith is null ? Task.CompletedTask : Task.FromException(FailWith);
        }

        public Task<PlotFolderFormViewModel> GetPlotFolderForEdit(PlotFolderIdentification plotFolderId) => throw new NotSupportedException();
        public Task<PlotFolderIdentification> CreatePlotFolder(PlotFolderFormViewModel model) => throw new NotSupportedException();
        public Task UpdatePlotFolder(PlotFolderFormViewModel model) => throw new NotSupportedException();
        public Task<PlotFolderDto[]> GetPlotFoldersList(ProjectIdentification projectId) => throw new NotSupportedException();
        public Task UnPublishVersion(PlotVersionIdentification version) => throw new NotSupportedException();
        public Task PublishVersion(PublishPlotElementViewModel model) => throw new NotSupportedException();
        public Task DeleteElement(PlotElementIdentification elementId) => throw new NotSupportedException();
        public Task UnDeleteElement(PlotElementIdentification elementId) => throw new NotSupportedException();
    }
}
