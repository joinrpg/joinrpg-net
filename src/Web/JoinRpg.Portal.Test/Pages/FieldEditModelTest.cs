using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DataModel.Mocks;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Portal.Pages.GamePages;
using JoinRpg.Web.ProjectMasterTools.Fields;
using JoinRpg.WebPortal.Managers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace JoinRpg.Portal.Test.Pages;

public class FieldEditModelTest
{
    private readonly MockedProject mock = new();

    [Fact]
    public async Task MissingField_NotFound()
    {
        var page = CreatePage(projectFieldId: 100500);

        var result = await page.OnGet();

        result.ShouldBeOfType<NotFoundResult>();
    }

    [Fact]
    public async Task DropdownField_FormAndValuesList()
    {
        var field = mock.AddField(f =>
        {
            f.FieldType = ProjectFieldType.Dropdown;
            f.FieldName = "Раса";
        });
        var page = CreatePage(field.Id.ProjectFieldId);

        var result = await page.OnGet();

        result.ShouldBeOfType<PageResult>();
        page.Form.FieldId.ShouldBe(field.Id);
        page.Navigation.Page.ShouldBe(FieldNavigationPage.EditField);
        page.ValuesList.ShouldNotBeNull().FieldId.ShouldBe(field.Id);
    }

    [Fact]
    public async Task StringField_NoValuesList()
    {
        var field = mock.AddField(f => f.FieldType = ProjectFieldType.String);
        var page = CreatePage(field.Id.ProjectFieldId);

        _ = await page.OnGet();

        page.ValuesList.ShouldBeNull();
    }

    private FieldEditModel CreatePage(int projectFieldId)
        => new(
            new FakeFieldClient(mock),
            new FieldSetupManager(new FakeCurrentUserAccessor(new UserIdentification(mock.Master.UserId)), new FakeProjectMetadataRepository(mock), currentProject: null!))
        {
            ProjectId = mock.ProjectInfo.ProjectId,
            ProjectFieldId = projectFieldId,
        };

    /// <summary>Форму отдаёт как настоящий клиент: по метаданным, несуществующее поле — исключение «не найдено».</summary>
    private sealed class FakeFieldClient(MockedProject mock) : IProjectFieldOperationsClient
    {
        public Task<ProjectFieldFormViewModel> GetFieldForEdit(ProjectFieldIdentification fieldId)
        {
            var field = mock.ProjectInfo.UnsortedFields.SingleOrDefault(f => f.Id == fieldId)
                ?? throw new JoinRpgEntityNotFoundException(fieldId.ProjectFieldId, nameof(ProjectFieldInfo));
            return Task.FromResult(new ProjectFieldFormViewModel { ProjectId = fieldId.ProjectId, FieldId = field.Id });
        }

        public Task Delete(ProjectFieldIdentification fieldId) => throw new NotSupportedException();
        public Task DeleteVariant(ProjectFieldVariantIdentification variantId) => throw new NotSupportedException();
        public Task DeleteUnusedVariants(ProjectFieldIdentification fieldId) => throw new NotSupportedException();
        public Task CreateTimeSlots(TimeSlotMassAddRequest request) => throw new NotSupportedException();
        public Task SortTimeSlotsByStartTime(ProjectFieldIdentification fieldId) => throw new NotSupportedException();
        public Task SortVariantsByLabel(ProjectFieldIdentification fieldId) => throw new NotSupportedException();
        public Task CreateVariants(FieldValuesMassAddRequest request) => throw new NotSupportedException();
        public Task<ProjectFieldSettingsViewModel> GetFieldSettings(ProjectIdentification projectId) => throw new NotSupportedException();
        public Task SaveFieldSettings(ProjectFieldSettingsViewModel model) => throw new NotSupportedException();
        public Task<ProjectFieldIdentification> CreateField(ProjectFieldFormViewModel model) => throw new NotSupportedException();
        public Task UpdateField(ProjectFieldFormViewModel model) => throw new NotSupportedException();
    }
}
