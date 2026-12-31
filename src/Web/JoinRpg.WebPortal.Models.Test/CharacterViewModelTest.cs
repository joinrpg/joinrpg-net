using JoinRpg.DataModel;
using JoinRpg.DataModel.Extensions;
using JoinRpg.DataModel.Mocks;
using JoinRpg.Web.Models.Characters;

namespace JoinRpg.WebPortal.Models.Test;

public class CharacterViewModelTest
{
    private readonly MockedProject _mock = new();

    [Fact]
    public void AddCharacterViewModelHaveSimpleFields()
    {
        var field = _mock.CreateField("Char1");
        var vm = CreateViewModel(_mock.Group);
        var fieldView = vm.Fields.ShouldNotBeNull().Field(field);

        _ = fieldView.ShouldNotBeNull();
        fieldView.Value.ShouldBeNull();
        fieldView.ShouldBeHidden();
        fieldView.ShouldBeEditable();

    }

    [Fact]
    public void AddCharacterViewModelWithConditionalField()
    {
        var field = _mock.CreateConditionalField(_mock.Group);
        var vm = CreateViewModel(_mock.Group);
        var fieldView = vm.Fields.ShouldNotBeNull().Field(field);

        _ = fieldView.ShouldNotBeNull();
        fieldView.Value.ShouldBeNull();
        fieldView.ShouldBeHidden();
        fieldView.ShouldBeEditable();

    }

    [Fact]
    public void AddCharacterViewModelWithConditionalFieldForChildGroup()
    {
        var childGroup = _mock.CreateCharacterGroup();
        childGroup.ParentCharacterGroupIds = [_mock.Group.CharacterGroupId];
        _mock.ReInitProjectInfo();
        var field = _mock.CreateConditionalField(_mock.Group);

        var vm = CreateViewModel(childGroup);

        vm.Fields.ShouldNotBeNull().Field(field).ShouldNotBeNull().ShouldBeEditable();
    }

    [Fact]
    public void AddCharacterViewModelWithoutConditionalField()
    {
        // Метаданные пересобираем до создания поля: иначе новой группы не будет в дереве групп.
        var groupForClaim = _mock.CreateCharacterGroup();
        _mock.ReInitProjectInfo();
        var field = _mock.CreateConditionalField(_mock.Group);

        var vm = CreateViewModel(groupForClaim);
        var fieldView = vm.Fields.ShouldNotBeNull().Field(field);

        _ = fieldView.ShouldNotBeNull();
        fieldView.Value.ShouldBeNull();
        fieldView.ShouldBeHidden();
        fieldView.ShouldBeReadonly();

    }

    private AddCharacterViewModel CreateViewModel(CharacterGroup group)
        => new AddCharacterViewModel().Fill(_mock.ProjectInfo, group.GetId(), new UserIdentification(_mock.Master.UserId));
}
