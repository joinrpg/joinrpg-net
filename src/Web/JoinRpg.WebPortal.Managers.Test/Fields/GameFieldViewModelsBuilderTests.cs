using JoinRpg.DataModel.Mocks;
using JoinRpg.DomainTypes;
using JoinRpg.WebPortal.Managers.Fields;

namespace JoinRpg.WebPortal.Managers.Test.Fields;

public class GameFieldViewModelsBuilderTests
{
    private readonly MockedProject _mock = new();

    /// <summary>
    /// #6407: удалять поле из сетки ролей можно, но в подтверждении удаления надо назвать эти сетки.
    /// </summary>
    [Fact]
    public void ToViewModels_FieldInRolesLists_ListsTheirNames()
    {
        var field = _mock.AddField(_ => { });
        AddRolesList(30, "Сетка Б", field.Id.ProjectFieldId);
        AddRolesList(31, "Сетка А", field.Id.ProjectFieldId);
        AddRolesList(32, "Без поля");
        _mock.ReInitProjectInfo();

        var item = ToViewModel(field.Id);

        item.UsedInRolesLists.ShouldBe(["Сетка А", "Сетка Б"]);
    }

    [Fact]
    public void ToViewModels_FieldNotInRolesLists_Empty()
    {
        var field = _mock.AddField(_ => { });
        var other = _mock.AddField(_ => { });
        AddRolesList(30, "Сетка", other.Id.ProjectFieldId);
        _mock.ReInitProjectInfo();

        var item = ToViewModel(field.Id);

        item.UsedInRolesLists.ShouldBeEmpty();
    }

    private Web.ProjectMasterTools.Fields.GameFieldListItemViewModel ToViewModel(ProjectFieldIdentification fieldId)
        => _mock.ProjectInfo.SortedFields
            .ToViewModels(_mock.ProjectInfo, new UserIdentification(_mock.Master.UserId))
            .Single(f => f.Id == fieldId);

    private void AddRolesList(int id, string name, params int[] fieldIds)
        => _mock.Project.ProjectRolesLists.Add(new DataModel.ProjectRolesList
        {
            Project = _mock.Project,
            ProjectId = _mock.Project.ProjectId,
            ProjectRolesListId = id,
            Name = name,
            FieldIds = fieldIds,
        });
}
