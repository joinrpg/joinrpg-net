using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.Portal.Controllers.WebApi;
using JoinRpg.Web.Plots;
using JoinRpg.Web.Plots.Elements;
using JoinRpg.Web.Plots.Folders;
using Microsoft.AspNetCore.Mvc;

namespace JoinRpg.Portal.Test.Controllers;

/// <summary>
/// Форма сюжета: проект из адреса (по нему проверены права) должен совпадать с проектом формы,
/// а отказ из-за названия доходит до мастера текстом.
/// </summary>
public class PlotControllerFolderFormTest
{
    private static readonly ProjectIdentification ProjectId = new(1611);
    private static readonly ProjectIdentification OtherProjectId = new(1612);

    private readonly FakeClient client = new();

    private PlotController CreateController() => new(client);

    private static PlotFolderFormViewModel Form(ProjectIdentification projectId, PlotFolderIdentification? folderId = null)
        => new() { ProjectId = projectId, PlotFolderId = folderId, PlotFolderTitleAndTags = "Сюжет" };

    [Fact]
    public async Task Create_OtherProject_Refused()
    {
        var result = await CreateController().CreatePlotFolder(ProjectId, Form(OtherProjectId));

        _ = result.Result.ShouldBeOfType<UnauthorizedResult>();
        client.Called.ShouldBeFalse();
    }

    [Fact]
    public async Task Update_OtherProject_Refused()
    {
        var result = await CreateController().UpdatePlotFolder(ProjectId, Form(OtherProjectId, new(OtherProjectId, 7)));

        _ = result.ShouldBeOfType<UnauthorizedResult>();
        client.Called.ShouldBeFalse();
    }

    [Fact]
    public async Task Update_FolderOfOtherProject_Refused()
    {
        var result = await CreateController().UpdatePlotFolder(ProjectId, Form(ProjectId, new(OtherProjectId, 7)));

        _ = result.ShouldBeOfType<UnauthorizedResult>();
        client.Called.ShouldBeFalse();
    }

    /// <summary>В форме — мастерский TODO: чужой сюжет через адрес своего проекта не отдаём.</summary>
    [Fact]
    public async Task GetForEdit_FolderOfOtherProject_Refused()
    {
        var result = await CreateController().GetPlotFolderForEdit(ProjectId, new(OtherProjectId, 7));

        _ = result.Result.ShouldBeOfType<UnauthorizedResult>();
        client.Called.ShouldBeFalse();
    }

    [Fact]
    public async Task Create_EditForm_BadRequest()
    {
        var result = await CreateController().CreatePlotFolder(ProjectId, Form(ProjectId, new(ProjectId, 7)));

        _ = result.Result.ShouldBeOfType<BadRequestResult>();
        client.Called.ShouldBeFalse();
    }

    [Fact]
    public async Task Update_CreateForm_BadRequest()
    {
        var result = await CreateController().UpdatePlotFolder(ProjectId, Form(ProjectId));

        _ = result.ShouldBeOfType<BadRequestResult>();
        client.Called.ShouldBeFalse();
    }

    [Fact]
    public async Task InvalidForm_BadRequestWithReason()
    {
        var controller = CreateController();
        controller.ModelState.AddModelError(nameof(PlotFolderFormViewModel.PlotFolderTitleAndTags), "Необходимо указать название сюжета");

        var result = await controller.UpdatePlotFolder(ProjectId, Form(ProjectId, new(ProjectId, 7)));

        result.ShouldBeOfType<BadRequestObjectResult>().Value.ShouldBe("Необходимо указать название сюжета");
        client.Called.ShouldBeFalse();
    }

    /// <summary>Название из одних тегов отвергает сервис — без перевода в 400 форма показала бы «Не удалось сохранить сюжет».</summary>
    [Fact]
    public async Task TitleOfTagsOnly_BadRequestWithReason()
    {
        client.FailWith = new FieldRequiredException("masterTitle");

        var created = await CreateController().CreatePlotFolder(ProjectId, Form(ProjectId));
        var updated = await CreateController().UpdatePlotFolder(ProjectId, Form(ProjectId, new(ProjectId, 7)));

        const string reason = "Необходимо указать название сюжета, а не только теги";
        created.Result.ShouldBeOfType<BadRequestObjectResult>().Value.ShouldBe(reason);
        updated.ShouldBeOfType<BadRequestObjectResult>().Value.ShouldBe(reason);
    }

    [Fact]
    public async Task Update_InvalidTag_BadRequestWithReason()
    {
        client.FailWith = new JoinValidationException("Тег слишком длинный");

        var result = await CreateController().UpdatePlotFolder(ProjectId, Form(ProjectId, new(ProjectId, 7)));

        result.ShouldBeOfType<BadRequestObjectResult>().Value.ShouldBe("Тег слишком длинный");
    }

    private sealed class FakeClient : IPlotClient
    {
        public bool Called { get; private set; }

        public Exception? FailWith { get; set; }

        public Task<PlotFolderIdentification> CreatePlotFolder(PlotFolderFormViewModel model)
        {
            Called = true;
            return FailWith is null
                ? Task.FromResult(new PlotFolderIdentification(ProjectId, 42))
                : Task.FromException<PlotFolderIdentification>(FailWith);
        }

        public Task UpdatePlotFolder(PlotFolderFormViewModel model)
        {
            Called = true;
            return FailWith is null ? Task.CompletedTask : Task.FromException(FailWith);
        }

        public Task<PlotFolderFormViewModel> GetPlotFolderForEdit(PlotFolderIdentification plotFolderId)
        {
            Called = true;
            return Task.FromResult(Form(plotFolderId.ProjectId, plotFolderId));
        }

        public Task<PlotFolderDto[]> GetPlotFoldersList(ProjectIdentification projectId) => throw new NotSupportedException();
        public Task CreatePlotElement(PlotElementCreateViewModel model) => throw new NotSupportedException();
        public Task UpdatePlotElement(PlotElementEditViewModel model) => throw new NotSupportedException();
        public Task UnPublishVersion(PlotVersionIdentification version) => throw new NotSupportedException();
        public Task PublishVersion(PublishPlotElementViewModel model) => throw new NotSupportedException();
        public Task DeleteElement(PlotElementIdentification elementId) => throw new NotSupportedException();
        public Task UnDeleteElement(PlotElementIdentification elementId) => throw new NotSupportedException();
    }
}
