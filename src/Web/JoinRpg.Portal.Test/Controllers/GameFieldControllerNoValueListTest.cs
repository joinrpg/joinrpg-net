using JoinRpg.DataModel.Mocks;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Portal.Controllers;
using JoinRpg.Web.Models;
using JoinRpg.WebPortal.Models.FieldSetup;
using Microsoft.AspNetCore.Mvc;

namespace JoinRpg.Portal.Test.Controllers;

/// <summary>
/// Форма нового значения открывается по прямой ссылке для любого поля. Если вариантов у поля
/// не бывает, вместо формы показываем ошибку (#6849).
/// </summary>
public class GameFieldControllerNoValueListTest
{
    private readonly ProjectFieldInfo field;
    private readonly GameFieldController controller;

    public GameFieldControllerNoValueListTest()
    {
        var mock = new MockedProject();
        field = mock.AddField(f => f.FieldType = ProjectFieldType.String);
        // Сервиса нет: до сохранения дойти не должно
        controller = new GameFieldController(
            fieldSetupService: null!,
            manager: null!,
            new FakeProjectMetadataRepository(mock),
            FixedBaseUriProvider.Locator());
    }

    [Fact]
    public async Task OpenForm_ShowsError()
        => ShouldBeError(await controller.CreateValue(field.Id.ProjectId, field.Id.ProjectFieldId));

    [Fact]
    public async Task SubmitForm_ShowsError()
        => ShouldBeError(await controller.CreateValue(new GameFieldDropdownValueCreateViewModel
        {
            ProjectId = field.Id.ProjectId,
            ProjectFieldId = field.Id.ProjectFieldId,
            Label = "Вариант",
        }));

    private void ShouldBeError(ActionResult result)
    {
        var view = result.ShouldBeOfType<ViewResult>();
        view.ViewName.ShouldBe("Error");
        view.Model.ShouldBeOfType<ErrorViewModel>().Message.ShouldContain(field.Name);
    }
}
