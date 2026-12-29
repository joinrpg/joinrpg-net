using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DataModel.Mocks;
using JoinRpg.Portal.Pages.GamePages;
using JoinRpg.Web.ProjectMasterTools.Fields;
using JoinRpg.WebPortal.Managers;

namespace JoinRpg.Portal.Test.Pages;

public class FieldCreateModelTest
{
    /// <summary>
    /// Настройку «Кто может менять» страница обязана задать сама: модель без неё не проходит валидацию.
    /// </summary>
    [Fact]
    public async Task NewField_EditableByMasterOnly()
    {
        var mock = new MockedProject();
        var page = new FieldCreateModel(new FieldSetupManager(
            new FakeCurrentUserAccessor(new UserIdentification(mock.Master.UserId)),
            new FakeProjectMetadataRepository(mock),
            currentProject: null!))
        {
            ProjectId = mock.ProjectInfo.ProjectId,
        };

        await page.OnGet();

        page.Form.IsCreating.ShouldBeTrue();
        page.Form.EditAccess.ShouldBe(FieldEditAccessViewModel.MasterOnly);
    }
}
