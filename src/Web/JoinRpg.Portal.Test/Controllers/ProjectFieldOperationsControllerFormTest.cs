using JoinRpg.DomainTypes;
using JoinRpg.Portal.Controllers.WebApi;
using JoinRpg.Web.ProjectMasterTools.Fields;
using Microsoft.AspNetCore.Mvc;

namespace JoinRpg.Portal.Test.Controllers;

/// <summary>
/// Форма поля: проект из адреса (по нему проверены права) должен совпадать с проектом формы,
/// а невалидная форма без <c>[ApiController]</c> до сервиса не доходит.
/// </summary>
public class ProjectFieldOperationsControllerFormTest
{
    private static readonly ProjectIdentification ProjectId = new(1611);
    private static readonly ProjectIdentification OtherProjectId = new(1612);

    private readonly FakeClient client = new();

    private ProjectFieldOperationsController CreateController()
        => new(fieldSetupService: null!, client, projectMetadataRepository: null!);

    private static ProjectFieldFormViewModel Form(ProjectIdentification projectId, ProjectFieldIdentification? fieldId = null)
        => new() { ProjectId = projectId, FieldId = fieldId, Name = "Поле", EditAccess = FieldEditAccessViewModel.MasterOnly };

    [Fact]
    public async Task CreateField_OtherProject_BadRequest()
    {
        var result = await CreateController().CreateField(ProjectId, Form(OtherProjectId));

        _ = result.Result.ShouldBeOfType<BadRequestResult>();
        client.Called.ShouldBeFalse();
    }

    [Fact]
    public async Task CreateField_EditForm_BadRequest()
    {
        var result = await CreateController().CreateField(ProjectId, Form(ProjectId, new(ProjectId, 7)));

        _ = result.Result.ShouldBeOfType<BadRequestResult>();
        client.Called.ShouldBeFalse();
    }

    [Fact]
    public async Task CreateField_InvalidForm_BadRequestWithReason()
    {
        var controller = CreateController();
        controller.ModelState.AddModelError(nameof(ProjectFieldFormViewModel.Name), "Укажите название поля");

        var result = await controller.CreateField(ProjectId, Form(ProjectId));

        result.Result.ShouldBeOfType<BadRequestObjectResult>().Value.ShouldBe("Укажите название поля");
        client.Called.ShouldBeFalse();
    }

    [Fact]
    public async Task CreateField_ValidForm_ReturnsNewFieldId()
    {
        var result = await CreateController().CreateField(ProjectId, Form(ProjectId));

        result.Result.ShouldBeOfType<OkObjectResult>().Value.ShouldBe(FakeClient.CreatedId);
    }

    [Fact]
    public async Task UpdateField_FieldOfOtherProject_BadRequest()
    {
        var result = await CreateController().UpdateField(ProjectId, Form(ProjectId, new(OtherProjectId, 7)));

        _ = result.ShouldBeOfType<BadRequestResult>();
        client.Called.ShouldBeFalse();
    }

    [Fact]
    public async Task UpdateField_OtherProject_BadRequest()
    {
        var result = await CreateController().UpdateField(ProjectId, Form(OtherProjectId, new(OtherProjectId, 7)));

        _ = result.ShouldBeOfType<BadRequestResult>();
        client.Called.ShouldBeFalse();
    }

    [Fact]
    public async Task UpdateField_CreateForm_BadRequest()
    {
        var result = await CreateController().UpdateField(ProjectId, Form(ProjectId));

        _ = result.ShouldBeOfType<BadRequestResult>();
        client.Called.ShouldBeFalse();
    }

    /// <summary>
    /// Форма без «Кто может менять» (страница открыта до выкатки ADR037) не должна закрыть поле от игроков.
    /// </summary>
    [Fact]
    public async Task UpdateField_InvalidForm_BadRequestWithReason()
    {
        var controller = CreateController();
        controller.ModelState.AddModelError(nameof(ProjectFieldFormViewModel.EditAccess), "Укажите, кто может менять поле");

        var result = await controller.UpdateField(ProjectId, Form(ProjectId, new(ProjectId, 7)));

        result.ShouldBeOfType<BadRequestObjectResult>().Value.ShouldBe("Укажите, кто может менять поле");
        client.Called.ShouldBeFalse();
    }

    [Fact]
    public async Task UpdateField_ValidForm_Saved()
    {
        var result = await CreateController().UpdateField(ProjectId, Form(ProjectId, new(ProjectId, 7)));

        _ = result.ShouldBeOfType<OkResult>();
        client.Called.ShouldBeTrue();
    }

    private sealed class FakeClient : IProjectFieldOperationsClient
    {
        public static readonly ProjectFieldIdentification CreatedId = new(ProjectId, 42);

        public bool Called { get; private set; }

        public Task<ProjectFieldIdentification> CreateField(ProjectFieldFormViewModel model)
        {
            Called = true;
            return Task.FromResult(CreatedId);
        }

        public Task UpdateField(ProjectFieldFormViewModel model)
        {
            Called = true;
            return Task.CompletedTask;
        }

        public Task<ProjectFieldFormViewModel> GetFieldForEdit(ProjectFieldIdentification fieldId) => throw new NotSupportedException();
        public Task Delete(ProjectFieldIdentification fieldId) => throw new NotSupportedException();
        public Task DeleteVariant(ProjectFieldVariantIdentification variantId) => throw new NotSupportedException();
        public Task DeleteUnusedVariants(ProjectFieldIdentification fieldId) => throw new NotSupportedException();
        public Task CreateTimeSlots(TimeSlotMassAddRequest request) => throw new NotSupportedException();
        public Task SortTimeSlotsByStartTime(ProjectFieldIdentification fieldId) => throw new NotSupportedException();
        public Task SortVariantsByLabel(ProjectFieldIdentification fieldId) => throw new NotSupportedException();
        public Task CreateVariants(FieldValuesMassAddRequest request) => throw new NotSupportedException();
        public Task<ProjectFieldSettingsViewModel> GetFieldSettings(ProjectIdentification projectId) => throw new NotSupportedException();
        public Task SaveFieldSettings(ProjectFieldSettingsViewModel model) => throw new NotSupportedException();
    }
}
